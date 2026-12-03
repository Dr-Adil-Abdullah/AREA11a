using System.Dynamic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Data.Sqlite;
using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Utils;

namespace Area11.Core.Services;

/// <summary>
/// Photos of medicines, customers and suppliers (F-41, Spec 17.1 &amp; D-21).
///
/// **The file lives in `data/photos`; the database keeps only its name** (rule U-19). That is why a
/// backup can be restored on another computer and still work: a path from the old machine would
/// point at nothing, while a name is found in the folder beside the restored database.
///
/// Three promises, and each is a test:
///   1. **a photo is copied, not moved** - the picture the owner picked stays where he had it;
///   2. **nothing is deleted** (D-00b) - "put away" sets `active = 0`, hides it from the gallery and
///      keeps the file on the disk and the name in the black box;
///   3. **the folder is never filled by accident** - a file bigger than <see cref="MaxBytes"/>, or of
///      a kind the program cannot show, is refused **before** anything is copied.
///
/// The camera: the window offers the Windows Camera app and then adds the picture it saved. A live
/// preview inside this program would need the Windows runtime component, which cannot be verified
/// on the build machine - and a camera that works in the shop beats one that only looks finished
/// (D-58).
/// </summary>
public sealed class PhotoService
{
    /// <summary>A phone photo is a few megabytes; anything past this is probably the wrong file.</summary>
    public const long MaxBytes = 12L * 1024 * 1024;

    /// <summary>The owner asked for two or three; six is room to spare and still a short list.</summary>
    public const int MaxPerRecord = 6;

    /// <summary>
    /// The owner's point D (2026-12-03): a **customer** keeps at most three pictures, while the
    /// medicine list stays at six and the four-to-six pictures already stored are NOT deleted. The
    /// limit only decides whether a NEW picture may be added - nothing here removes a photo, so a
    /// customer who already has five keeps all five and is simply told to put one away first.
    /// </summary>
    public static int LimitFor(string entity) => PhotoEntity.Clean(entity) == PhotoEntity.Customer
        ? 3
        : MaxPerRecord;

    /// <summary>
    /// Point G: the exact sentence <see cref="Add"/> returns when the record is full, built here so
    /// the multi-picture run can recognise it without a second copy of the number or the wording.
    /// One builder, two readers - the window and <c>MultiPhotoAdd</c>.
    /// </summary>
    public static string LimitMessage(string? entity, int limit) =>
        "This " + PhotoEntity.LabelFor(entity).ToLowerInvariant() + " already has "
        + limit + " photos. Put one away first.";

    /// <summary>True for the one refusal that means "nothing more fits" (see <see cref="LimitMessage"/>).</summary>
    public static bool IsLimitMessage(string? message) =>
        !string.IsNullOrWhiteSpace(message)
        && message.Contains("already has", StringComparison.OrdinalIgnoreCase)
        && message.EndsWith("Put one away first.", StringComparison.OrdinalIgnoreCase);

    // No .webp: Windows' own picture reader (WPF) cannot decode it without an extra codec pack, and
    // a photo the shop can add but not look at is worse than one it cannot add at all.
    private static readonly string[] Allowed =
    {
        ".jpg", ".jpeg", ".png", ".bmp", ".gif"
    };

    private readonly Database _db;
    private readonly AuditService _audit;
    private readonly PermissionService _permissions;
    private readonly LogService _log;

    /// <param name="photosFolder">Tests pass their own folder; the shop uses %ProgramData%\Area11\photos.</param>
    public PhotoService(
        Database db,
        AuditService audit,
        PermissionService permissions,
        LogService log,
        string? photosFolder = null)
    {
        _db = db;
        _audit = audit;
        _permissions = permissions;
        _log = log;

        PhotosFolder = string.IsNullOrWhiteSpace(photosFolder) ? AppPaths.PhotosFolder : photosFolder;
        try
        {
            Directory.CreateDirectory(PhotosFolder);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            // The shop must still start (حصہ ۱۰). The folder audit reports the state and Add
            // re-creates the folder right before it copies - or refuses plainly when it cannot.
            _log.Error("The photos folder could not be created at startup: " + PhotosFolder, exception);
        }
    }

    public string PhotosFolder { get; }

    /// <summary>
    /// Portion 17: a stored file name becomes the full path the screen binds - or null when there
    /// is no name or the file is gone. The one formula every thumbnail list delegates to (the
    /// Counter and the Products list used to carry private copies of these three lines).
    /// </summary>
    public string? CoverPath(string? fileName)
    {
        // Stored names can come from imported/restored data. Use the same boundary for
        // thumbnails, bulk covers, galleries, cover selection and full-size reads.
        if (string.IsNullOrWhiteSpace(fileName) || fileName != fileName.Trim()
            || Path.IsPathRooted(fileName) || fileName.Contains("..", StringComparison.Ordinal)
            || fileName.IndexOfAny(new[] { '/', '\\', ':', '*', '?', '"', '<', '>', '|', '\0' }) >= 0)
        {
            return null;
        }

        var path = Path.Combine(PhotosFolder, fileName);

        return File.Exists(path) ? path : null;
    }

    /// <summary>
    /// Portion 17: the cover of many records in one query - the same cover rule the product list
    /// uses (active, first by sort order), resolved to full paths, missing files skipped. Plain
    /// dictionary, never a failure: thumbnails are decoration, and a list must never fail because
    /// of them. Unknown entity, no permission, no ids - all answer empty, and the reason is logged.
    ///
    /// The reviewed privacy rule (P17): product covers are open to whoever sees the list (the
    /// Counter has always shown them); customer, supplier and staff covers keep their module's
    /// gate, exactly like their galleries. All covers require a current active same-role account;
    /// product decoration is not a grant to open the Products gallery.
    /// </summary>
    public Dictionary<int, string> CoversFor(User? user, string entity, IEnumerable<int> ids)
    {
        var covers = new Dictionary<int, string>();
        var key = PhotoEntity.Clean(entity);

        if (!PhotoEntity.IsKnown(key))
        {
            return covers;
        }

        if (key != PhotoEntity.Product && !_permissions.Can(user, PhotoEntity.ModuleFor(key)))
        {
            return covers;
        }

        var wanted = ids.Where(id => id > 0).Distinct().ToList();

        if (wanted.Count == 0)
        {
            return covers;
        }

        try
        {
            using var connection = _db.Open();
            if (key == PhotoEntity.Product) RequireActor(connection, user);
            else SnapshotReadAccess.Require(_db, connection, _permissions, user, PhotoEntity.ModuleFor(key));

            // One row per record: the cover subquery is the same rule as the product list's.
            // Expando carries a number of ids no anonymous object can spell (the P10 precedent).
            var names = new List<string>();
            IDictionary<string, object?> parameters = new ExpandoObject();
            for (var index = 0; index < wanted.Count; index++)
            {
                var name = "id" + index.ToString(CultureInfo.InvariantCulture);
                names.Add("@" + name);
                parameters[name] = wanted[index];
            }

            parameters["entity"] = key;

            // StringBuilder, not one literal: the id list is as long as the page (P10 precedent).
            var sql = new StringBuilder(@"
SELECT DISTINCT entity_id AS entityId, (SELECT ph.file_name FROM photos ph
WHERE ph.entity = @entity AND ph.entity_id = photos.entity_id AND IFNULL(ph.active, 1) = 1
ORDER BY ph.sort_order, ph.id LIMIT 1) AS fileName
FROM photos WHERE entity = @entity AND entity_id IN (");
            sql.Append(string.Join(", ", names));
            sql.Append(");");

            var rows = _db.Query<CoverRow>(connection, sql.ToString(), parameters);

            foreach (var row in rows)
            {
                var path = CoverPath(row.FileName);

                if (path is not null)
                {
                    covers[row.EntityId] = path;
                }
            }
        }
        catch (Exception exception)
        {
            _log.Error("The covers could not be listed.", exception);
        }

        return covers;
    }

    /// <summary>The photos of one record, in the order they were added. Hidden ones only if asked.</summary>
    public ServiceResult<List<PhotoItem>> List(
        User? user,
        string entity,
        int entityId,
        bool includeHidden = false)
    {
        if (!PhotoEntity.IsKnown(entity))
        {
            return ServiceResult<List<PhotoItem>>.Fail("That kind of record has no photos.");
        }

        var key = PhotoEntity.Clean(entity);

        if (!_permissions.Can(user, PhotoEntity.ModuleFor(key)))
        {
            return ServiceResult<List<PhotoItem>>.Fail("You do not have permission to see these photos.");
        }

        try
        {
            using var connection = _db.Open();
            RequireGallery(connection, user, key, entityId);

            var rows = _db.Query<PhotoItem>(connection, @"
SELECT id AS id, entity AS entity, entity_id AS entityId, file_name AS fileName,
       sort_order AS sortOrder, created_at AS createdAt, IFNULL(active, 1) AS isActive
FROM photos
WHERE entity = @entity AND entity_id = @entityId
  AND (@includeHidden = 1 OR IFNULL(active, 1) = 1)
ORDER BY sort_order, id;",
                new { entity = key, entityId, includeHidden = includeHidden ? 1 : 0 });

            foreach (var row in rows)
            {
                row.FullPath = CoverPath(row.FileName) ?? string.Empty;
                row.Exists = File.Exists(row.FullPath);
            }

            return ServiceResult<List<PhotoItem>>.Success(rows);
        }
        catch (ValidationException exception) { return ServiceResult<List<PhotoItem>>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error($"The photos of {key} {entityId} could not be listed.", exception);
            return ServiceResult<List<PhotoItem>>.Fail(
                "The photos could not be loaded. Refresh and try again.");
        }
    }

    /// <summary>
    /// Copies a picture into the shop's photo folder and records its name. The original stays where
    /// the owner had it. Only a confirmed no-commit permits removal of our newly owned copy;
    /// unknown outcomes retain it for verification. Cleanup I/O failures may leave a logged orphan.
    /// </summary>
    public ServiceResult<PhotoItem> Add(User? user, string entity, int entityId, string? sourcePath)
    {
        var outcome = new TransactionOutcome();
        if (!PhotoEntity.IsKnown(entity))
        {
            return new ServiceResult<PhotoItem> { Error = "That kind of record has no photos.", NoCommitConfirmed = true };
        }

        var key = PhotoEntity.Clean(entity);

        if (!_permissions.Can(user, PhotoEntity.ModuleFor(key)))
        {
            return new ServiceResult<PhotoItem> { Error = "You do not have permission to add a photo.", NoCommitConfirmed = true };
        }

        var source = (sourcePath ?? string.Empty).Trim();

        var sourceError = ValidateSource(sourcePath);

        if (sourceError is not null)
        {
            return new ServiceResult<PhotoItem> { Error = sourceError, NoCommitConfirmed = true };
        }

        string? copiedPath = null;

        try
        {
            return _db.Tx(connection =>
                AddInTransaction(connection, user, key, entityId, source, out copiedPath), outcome);
        }
        catch (Exception exception)
        {
            DiscardCopy(copiedPath, outcome, _log);

            _log.Error($"A photo of {key} {entityId} could not be added.", exception);
            return new ServiceResult<PhotoItem> { Error = outcome.NoCommitConfirmed
                ? "The photo was not saved. Any leftover copy is logged; refresh before retrying."
                : "The photo outcome is unconfirmed. Any owned copy was retained; verify the gallery and photo folder before retrying.",
                NoCommitConfirmed = outcome.NoCommitConfirmed };
        }
    }

    /// <summary>
    /// File checks only: the picture exists, is a picture, is not empty, fits the limit, and its
    /// bytes actually look like the kind the name claims (renamed documents and half-copied files
    /// must not reach the shop's folder -حصہ ۱۰). Reads only the head and the tail; a valid
    /// file passes without a full decode, and a lying file is refused before anything is copied.
    /// </summary>
    internal string? ValidateSource(string? sourcePath)
    {
        var source = (sourcePath ?? string.Empty).Trim();

        if (source.Length == 0 || !File.Exists(source))
        {
            return "That file is not there any more. Choose it again.";
        }

        var extension = Path.GetExtension(source).ToLowerInvariant();

        if (!Allowed.Contains(extension))
        {
            return "Only a picture can be added (" + string.Join(", ", Allowed) + ").";
        }

        long size;

        try
        {
            size = new FileInfo(source).Length;
        }
        catch (Exception exception)
        {
            return "The file could not be read. " + exception.Message;
        }

        if (size <= 0)
        {
            return "That file is empty.";
        }

        if (size > MaxBytes)
        {
            return "That picture is " + (size / (1024 * 1024)) + " MB - the limit is "
                + (MaxBytes / (1024 * 1024)) + " MB. Take it again at a smaller size.";
        }

        return ValidateImageBytes(source, extension);
    }

    /// <summary>
    /// Magic-byte and end-of-stream integrity. A store-front camera never produces a file
    /// that fails these; a renamed document or an interrupted copy almost always does.
    /// </summary>
    internal static string? ValidateImageBytes(string path, string extension)
    {
        const int headSize = 16;
        var head = new byte[headSize];
        var tail = new byte[8];

        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var length = stream.Length;
            var headRead = (int)Math.Min(headSize, length);
            stream.ReadExactly(head.AsSpan(0, headRead));
            if (length > headRead)
            {
                stream.Seek(Math.Max(0, length - tail.Length), SeekOrigin.Begin);
                stream.ReadExactly(tail);
            }

            switch (extension)
            {
                case ".jpg":
                case ".jpeg":
                    if (headRead >= 3 && head[0] == 0xFF && head[1] == 0xD8 && head[2] == 0xFF
                        && (length >= 2 && EndsWith(head, tail, length, new byte[] { 0xFF, 0xD9 }, window: 16)))
                    {
                        return null;
                    }

                    return "That file is not a real JPEG picture - it may be renamed or half-copied. Take the photo again or pick the original picture file.";
                case ".png":
                    if (headRead >= 8
                        && head[0] == 0x89 && head[1] == 0x50 && head[2] == 0x4E && head[3] == 0x47
                        && head[4] == 0x0D && head[5] == 0x0A && head[6] == 0x1A && head[7] == 0x0A
                        && Contains(head, tail, length, new byte[] { 0x49, 0x45, 0x4E, 0x44 }, window: 16)) // "IEND"
                    {
                        return null;
                    }

                    return "That file is not a real PNG picture - it may be renamed or half-copied. Take the photo again or pick the original picture file.";
                case ".gif":
                    if (headRead >= 6
                        && head[0] == (byte)'G' && head[1] == (byte)'I' && head[2] == (byte)'F'
                        && head[3] == (byte)'8' && (head[4] == (byte)'7' || head[4] == (byte)'9') && head[5] == (byte)'a'
                        && EndsWithByte(head, tail, length, 0x3B, window: 4))
                    {
                        return null;
                    }

                    return "That file is not a real GIF picture - it may be renamed or half-copied. Take the photo again or pick the original picture file.";
                case ".bmp":
                    if (headRead >= 2 && head[0] == (byte)'B' && head[1] == (byte)'M' && length >= 26)
                    {
                        return null;
                    }

                    return "That file is not a real BMP picture - it may be renamed or half-copied. Take the photo again or pick the original picture file.";
                default:
                    return "Only a picture can be added (.jpg, .jpeg, .png, .bmp, .gif).";
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            return "The file could not be read to check it is a picture. " + exception.Message;
        }
    }

    // Reads head+tail together: a real image's end marker may be split across the boundary of a
    // tiny file (length <= 16 shows up in head), and a half-copied file fails the tail check.
    private static IEnumerable<byte> JointWindow(byte[] head, byte[] tail, long length, int window)
    {
        if (length <= head.Length)
        {
            return head.Take((int)length);
        }

        var span = new List<byte>(head.Length + tail.Length);
        span.AddRange(head.Take((int)Math.Min(window, head.Length)));
        span.AddRange(tail);
        return span;
    }

    private static bool Contains(byte[] head, byte[] tail, long length, byte[] needle, int window)
    {
        var joint = JointWindow(head, tail, length, window).ToArray();
        for (var i = 0; i + needle.Length <= joint.Length; i++)
        {
            var ok = true;
            for (var j = 0; j < needle.Length; j++)
            {
                if (joint[i + j] != needle[j]) { ok = false; break; }
            }

            if (ok) return true;
        }

        return false;
    }

    private static bool EndsWith(byte[] head, byte[] tail, long length, byte[] suffix, int window)
        => Contains(head, tail, length, suffix, window);

    private static bool EndsWithByte(byte[] head, byte[] tail, long length, byte value, int window)
    {
        var joint = JointWindow(head, tail, length, window).ToArray();
        for (var i = joint.Length - 1; i >= Math.Max(0, joint.Length - window); i--)
        {
            if (joint[i] == value) return true;
        }

        return false;
    }

    // Caller owns the transaction: the staged photo of a new record shares the creator's commit,
    // so a failed creation rolls the photo row back with the parent. The copied file is reported
    // through copiedPath; the caller must pass it AND the observed transaction outcome to
    // DiscardCopy after failure. SQLite cannot roll back a file; unknown commit must retain it.
    internal ServiceResult<PhotoItem> AddInTransaction(
        Microsoft.Data.Sqlite.SqliteConnection connection,
        User? user, string key, int entityId, string source, out string? copiedPath)
    {
        copiedPath = null;

        var writer = RequireGallery(connection, user, key, entityId);

        var recordExists = RecordExists(connection, key, entityId);

        if (!recordExists)
        {
            return new ServiceResult<PhotoItem> { Error =
                PhotoEntity.LabelFor(key) + " is not in the list any more, so a photo cannot be attached.", NoCommitConfirmed = true };
        }

        var activeCount = Convert.ToInt32(_db.Scalar(connection, @"
SELECT COUNT(1) FROM photos
WHERE entity = @entity AND entity_id = @entityId AND IFNULL(active, 1) = 1;",
            new { entity = key, entityId }) ?? 0);

        var limit = LimitFor(key);
        if (activeCount >= limit)
        {
            // Existing pictures are left alone on purpose (point D): over the limit is a reason to
            // stop ADDING, never a reason to delete what the shop already has. The sentence is built
            // once (point G) so the multi-picture run can recognise it.
            return new ServiceResult<PhotoItem> { Error = LimitMessage(key, limit), NoCommitConfirmed = true };
        }

        var nextOrder = Convert.ToInt32(_db.Scalar(connection, @"
SELECT IFNULL(MAX(sort_order), 0) + 1 FROM photos WHERE entity = @entity AND entity_id = @entityId;",
            new { entity = key, entityId }) ?? 1);

        // The photos folder may have been removed from outside; recreate it before the copy so a
        // transient wipe does not turn into a failed Add after validation already passed.
        Directory.CreateDirectory(PhotosFolder);

        // Readable prefix plus a random suffix; exclusive creation, never overwrite or delete a
        // collision owned by somebody else. copiedPath is set immediately after owning the output.
        var extension = Path.GetExtension(source).ToLowerInvariant();
        var name = key + "-" + entityId + "-"
                   + TimeSource.Now.ToString("yyyyMMdd-HHmmss-fff", System.Globalization.CultureInfo.InvariantCulture)
                   + "-" + Guid.NewGuid().ToString("N") + extension;
        var destination = Path.Combine(PhotosFolder, name);
        using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read))
            CopyOwned(input, destination, MaxBytes, out copiedPath);

        _db.Execute(connection, @"
INSERT INTO photos(entity, entity_id, file_name, sort_order, active, created_at)
VALUES(@entity, @entityId, @fileName, @sortOrder, 1, @at);",
            new
            {
                entity = key,
                entityId,
                fileName = name,
                sortOrder = nextOrder,
                at = Clock.Now()
            });

        var photoId = (int)_db.NextId(connection);

        _audit.Record(connection, writer, PhotoEntity.ModuleFor(key), "photo_add",
            "photos", photoId.ToString(), newValue: name,
            details: PhotoEntity.LabelFor(key) + " " + entityId);

        return ServiceResult<PhotoItem>.Success(new PhotoItem
        {
            Id = photoId,
            Entity = key,
            EntityId = entityId,
            FileName = name,
            SortOrder = nextOrder,
            IsActive = true,
            CreatedAt = Clock.Now(),
            FullPath = destination,
            Exists = true
        });
    }

    /// <summary>Exclusive bounded copy. An out path means this invocation created that file.
    /// Callers retain it on unknown DB outcome and clean it only after proven no-commit.</summary>
    internal static void CopyOwned(Stream source, string destination, long limit, out string? ownedPath)
    {
        ownedPath = null;
        using var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        ownedPath = destination;
        var buffer = new byte[64 * 1024];
        long total = 0;
        int read;
        while ((read = source.Read(buffer, 0, buffer.Length)) != 0)
        {
            if (read > limit - total) throw new ValidationException("The picture grew beyond the permitted size while copying.");
            output.Write(buffer, 0, read);
            total += read;
        }
        if (total == 0) throw new ValidationException("The picture became empty while copying.");
        output.Flush(flushToDisk: true);
    }

    /// <summary>Only for the owned out path above; never for an arbitrary gallery/source file.
    /// Does not construct PhotoService or create a folder in an error handler.</summary>
    internal static void DiscardCopy(string? path, TransactionOutcome outcome, LogService log)
    {
        if (string.IsNullOrEmpty(path)) return;
        if (!outcome.NoCommitConfirmed)
        {
            log.Info("Unconfirmed photo outcome; owned copy retained for verification: " + path);
            return;
        }
        try { File.Delete(path); }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            log.Info("A copied photo could not be removed after confirmed no-commit; verify before cleanup: " + path);
        }
        catch (Exception)
        {
            // Any other failure (permissions model quirks, sharing races) still leaves the copy
            // for the owner to verify and remove by hand - never crash the error path.
            log.Info("A copied photo could not be removed after confirmed no-commit; verify before cleanup: " + path);
        }
    }

    /// <summary>
    /// Takes a photo out of the gallery **without deleting it** (D-00b): the row stays, the file
    /// stays, `active` becomes 0 and the black box says who did it.
    /// </summary>
    public ServiceResult Hide(User? user, int photoId)
    {
        return ChangeActive(user, photoId, false);
    }

    /// <summary>
    /// Makes an active product photo the first thumbnail without deleting or copying any file.
    /// All order changes and the audit row share the same transaction. Hidden photos remain hidden.
    /// </summary>
    public ServiceResult SetProductCover(User? user, int photoId)
    {
        if (!_permissions.Can(user, Modules.Products))
        {
            return ServiceResult.Fail("You do not have permission to change product photos.");
        }

        try
        {
            return _db.Tx(connection =>
            {
                var selected = _db.QuerySingle<PhotoItem>(connection, @"
SELECT id, entity, entity_id AS entityId, file_name AS fileName,
       sort_order AS sortOrder, IFNULL(active, 1) AS isActive
FROM photos WHERE id = @id;", new { id = photoId });
                if (selected is null || selected.Entity != PhotoEntity.Product || !selected.IsActive)
                {
                    return ServiceResult.Fail("Choose an active product photo.");
                }
                var writer = RequireGallery(connection, user, selected.Entity, selected.EntityId);
                if (CoverPath(selected.FileName) is null)
                {
                    return ServiceResult.Fail("That photo file is missing; choose an available photo.");
                }

                var rows = _db.Query<PhotoItem>(connection, @"
SELECT id, sort_order AS sortOrder, IFNULL(active, 1) AS isActive FROM photos
WHERE entity = @entity AND entity_id = @entityId ORDER BY sort_order, id;",
                    new { entity = PhotoEntity.Product, entityId = selected.EntityId });
                var firstActive = rows.FirstOrDefault(row => row.IsActive);
                if (firstActive?.Id == selected.Id)
                {
                    return ServiceResult.Success();
                }

                // Put the selected photo before every row, including hidden photos: restoring an
                // older hidden item must not silently steal the cover. Keep the rest in their order.
                var ordered = rows.OrderBy(row => row.Id == selected.Id ? 0 : 1).ToList();
                for (var index = 0; index < ordered.Count; index++)
                {
                    _db.Execute(connection, "UPDATE photos SET sort_order = @sort WHERE id = @id;",
                        new { sort = index + 1, id = ordered[index].Id });
                }
                _audit.Record(connection, writer, Modules.Products, "photo_cover_changed", "photos",
                    selected.Id.ToString(), oldValue: firstActive?.Id.ToString(),
                    newValue: selected.Id.ToString(), details: "Product " + selected.EntityId);
                return ServiceResult.Success();
            });
        }
        catch (ValidationException exception) { return ServiceResult.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error($"The product photo {photoId} could not be made the cover.", exception);
            return ServiceResult.Fail("The cover photo could not be changed.");
        }
    }

    /// <summary>Puts a hidden photo back in the gallery - the same row, the same file.</summary>
    public ServiceResult Restore(User? user, int photoId)
    {
        return ChangeActive(user, photoId, true);
    }

    /// <summary>
    /// Only the signed-in person's own avatar, not an arbitrary user's gallery. Staff administrators
    /// manage user photos through List/Add/Hide; ordinary staff cannot enumerate those galleries.
    /// An inactive account and a missing or unsafe file both fall back to initials in the shell.
    /// </summary>
    public ServiceResult<string> OwnAvatar(User? user)
    {
        if (user is null || user.Id <= 0)
        {
            return ServiceResult<string>.Fail("Sign in to see your photo.");
        }
        try
        {
            using var connection = _db.Open();
            RequireActor(connection, user);
            var file = _db.QuerySingle<string>(connection, @"
SELECT p.file_name FROM photos p JOIN users u ON u.id = p.entity_id AND u.active = 1
WHERE p.entity = 'user' AND p.entity_id = @id AND IFNULL(p.active, 1) = 1
ORDER BY p.sort_order, p.id LIMIT 1;", new { id = user.Id });
            var path = CoverPath(file);
            if (path is null)
                return ServiceResult<string>.Fail("No available profile photo.");
            return File.Exists(path) ? ServiceResult<string>.Success(path)
                : ServiceResult<string>.Fail("No available profile photo.");
        }
        catch (Exception exception)
        {
            _log.Error("The signed-in person's photo could not be loaded.", exception);
            return ServiceResult<string>.Fail("The profile photo could not be loaded.");
        }
    }

    /// <summary>The file to show or print. Refuses a path that escaped the photo folder.</summary>
    public ServiceResult<string> PathOf(User? user, int photoId)
    {
        var found = Read(user, photoId);

        if (!found.Ok || found.Value is null)
        {
            return ServiceResult<string>.Fail(found.Error ?? "That photo is not there any more.");
        }

        return ServiceResult<string>.Success(found.Value.FullPath);
    }

    /// <summary>The folder the camera app and the file picker should start in.</summary>
    public static string CameraHint =>
        "The Windows Camera app saves the picture in Pictures\\Camera Roll. Take it, then press "
        + "\"Add a photo\" and pick the newest file. The picture is copied into the shop's folder, so "
        + "deleting it from Pictures later does not lose it.";


    /// <summary>
    /// Owner-only, read-only accounting of the photo folder (حصہ ۱۰، «باقی فائلوں کا حساب»).
    /// Lists what the database references, what on disk is referenced by nothing, and which
    /// referenced files are missing. NEVER deletes anything: unknown outcomes are the owner's
    /// call, and the historical app icons in the folder are not photos (they are kept as-is).
    /// Writes one audit row ("photo_folder_audit") with the counts.
    /// </summary>
    public ServiceResult<PhotoFolderAudit> AuditFolder(User? user)
    {
        try
        {
            using var connection = _db.Open();
            var writer = RequireActor(connection, user);
            if (writer.Role != "owner")
            {
                return ServiceResult<PhotoFolderAudit>.Fail("Only the owner can audit the photo folder.");
            }

            // Every name the database knows, active or put away.
            var allNames = _db.Query<string>(connection, "SELECT file_name FROM photos;", null);
            var activeCount = Convert.ToInt64(_db.Scalar(connection,
                "SELECT COUNT(1) FROM photos WHERE IFNULL(active, 1) = 1;", null) ?? 0);
            var hiddenCount = Convert.ToInt64(_db.Scalar(connection,
                "SELECT COUNT(1) FROM photos WHERE IFNULL(active, 1) <> 1;", null) ?? 0);

            // Historical + current app icons share this folder (§PHOTOS.md); they are not photos.
            var iconNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                var raw = _db.QuerySingle<string>(connection,
                    "SELECT value FROM settings WHERE key = 'appearance.iconFileName';", null);
                var trimmed = (raw ?? string.Empty).Trim();
                const char quote = '"';
                if (trimmed.Length >= 2 && trimmed[0] == quote && trimmed[trimmed.Length - 1] == quote)
                {
                    trimmed = trimmed.Substring(1, trimmed.Length - 2);
                }

                if (trimmed.Length > 0) iconNames.Add(trimmed);
            }
            catch
            {
                // An unreadable setting must not sink the audit; the area11-icon- pattern below still holds.
            }

            var referencedNames = new HashSet<string>(allNames, StringComparer.OrdinalIgnoreCase);
            var onDisk = Directory.Exists(PhotosFolder)
                ? Directory.GetFiles(PhotosFolder).Select(Path.GetFileName).Where(n => n is not null).Cast<string>().ToList()
                : new List<string>();

            var unreferenced = onDisk
                .Where(name => !referencedNames.Contains(name)
                    && !iconNames.Contains(name)
                    && !name.StartsWith("area11-icon-", StringComparison.OrdinalIgnoreCase))
                .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var missing = referencedNames
                .Where(name => !File.Exists(Path.Combine(PhotosFolder, name)))
                .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            long unreferencedBytes = 0;
            foreach (var name in unreferenced)
            {
                try { unreferencedBytes += new FileInfo(Path.Combine(PhotosFolder, name)).Length; }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    // A file that cannot be measured is reported as unreferenced without a byte count.
                }
            }

            var audit = new PhotoFolderAudit
            {
                ReferencedActive = (int)activeCount,
                ReferencedHidden = (int)hiddenCount,
                MissingFiles = missing.Take(200).ToList(),
                UnreferencedFiles = unreferenced.Take(200).ToList(),
                UnreferencedBytes = unreferencedBytes
            };

            _audit.Record(connection, writer, Modules.Settings, "photo_folder_audit", "photos", null,
                details: $"active={audit.ReferencedActive}; hidden={audit.ReferencedHidden}; "
                    + $"missing={missing.Count}; unreferenced={unreferenced.Count}; unreferencedBytes={unreferencedBytes}");
            _log.Info($"Photo folder audit: {audit.ReferencedActive} active, {audit.ReferencedHidden} put away, {missing.Count} missing, {unreferenced.Count} unreferenced.");

            return ServiceResult<PhotoFolderAudit>.Success(audit);
        }
        catch (ValidationException exception) { return ServiceResult<PhotoFolderAudit>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("The photo folder audit could not be made.", exception);
            return ServiceResult<PhotoFolderAudit>.Fail("The photo folder could not be checked. Refresh and try again.");
        }
    }

    // ------------------------------------------------------------------ helpers

    private ServiceResult ChangeActive(User? user, int photoId, bool active)
    {
        try
        {
            return _db.Tx(connection =>
            {
                var row = _db.QuerySingle<PhotoItem>(connection, @"
SELECT id AS id, entity AS entity, entity_id AS entityId, file_name AS fileName,
       sort_order AS sortOrder, created_at AS createdAt, IFNULL(active, 1) AS isActive
FROM photos WHERE id = @id;", new { id = photoId });

                if (row is null)
                {
                    return ServiceResult.Fail("That photo is not in the list any more.");
                }

                var writer = RequireGallery(connection, user, row.Entity, row.EntityId);

                if (row.IsActive == active)
                {
                    return ServiceResult.Success();
                }

                _db.Execute(connection, "UPDATE photos SET active = @active WHERE id = @id;",
                    new { active = active ? 1 : 0, id = photoId });

                _audit.Record(connection, writer, PhotoEntity.ModuleFor(row.Entity),
                    active ? "photo_restore" : "photo_hide", "photos", photoId.ToString(),
                    oldValue: row.IsActive ? "visible" : "put away",
                    newValue: active ? "visible" : "put away",
                    details: row.FileName);

                return ServiceResult.Success();
            });
        }
        catch (ValidationException exception) { return ServiceResult.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error($"The photo {photoId} could not be changed.", exception);
            return ServiceResult.Fail("The photo could not be changed. Refresh and try again.");
        }
    }

    private ServiceResult<PhotoItem> Read(User? user, int photoId)
    {
        try
        {
            using var connection = _db.Open();

            var row = _db.QuerySingle<PhotoItem>(connection, @"
SELECT id AS id, entity AS entity, entity_id AS entityId, file_name AS fileName,
       sort_order AS sortOrder, created_at AS createdAt, IFNULL(active, 1) AS isActive
FROM photos WHERE id = @id;", new { id = photoId });

            if (row is null)
            {
                return ServiceResult<PhotoItem>.Fail("That photo is not in the list any more.");
            }

            RequireGallery(connection, user, row.Entity, row.EntityId);

            var path = CoverPath(row.FileName);
            if (path is null)
                return ServiceResult<PhotoItem>.Fail("The picture is missing or outside the photos folder.");
            row.FullPath = path;
            row.Exists = true;

            return ServiceResult<PhotoItem>.Success(row);
        }
        catch (ValidationException exception) { return ServiceResult<PhotoItem>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error($"The photo {photoId} could not be read.", exception);
            return ServiceResult<PhotoItem>.Fail("The photo could not be read. Refresh and try again.");
        }
    }

    /// <summary>Current gallery check with Desktop-enabled proof;not a token for other hosts.</summary>
    public ServiceResult CheckAccess(User? user, string entity, int entityId)
    {
        try
        {
            _db.Read(connection => RequireGallery(connection, user, entity, entityId));
            return ServiceResult.Success();
        }
        catch (ValidationException exception) { return ServiceResult.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("Photo access could not be checked.", exception);
            return ServiceResult.Fail("Photo access could not be checked. Refresh and try again.");
        }
    }

    private User RequireActor(SqliteConnection connection, User? actor)
    {
        _db.Sessions.Require(actor);
        if (actor is not { Active: true } || actor.Id <= 0)
            throw new ValidationException("Sign in with an active account to use photos.");
        var current = _db.QuerySingle<User>(connection,
            "SELECT id, name, role, active FROM users WHERE id = @id;", new { id = actor.Id });
        if (current is not { Active: true } || current.Kind != actor.Kind)
            throw new ValidationException("The account has changed. Sign in again to use photos.");
        _db.Sessions.Carry(actor, current);
        return current;
    }

    private User RequireGallery(SqliteConnection connection, User? actor, string entity, int entityId)
    {
        if (!PhotoEntity.IsKnown(entity) || entityId <= 0)
            throw new ValidationException("Choose a supported record for photos.");
        var key = PhotoEntity.Clean(entity);
        var current = SnapshotReadAccess.Require(_db, connection, _permissions, actor, PhotoEntity.ModuleFor(key));
        var table = key switch
        {
            PhotoEntity.Product => "products", PhotoEntity.Customer => "customers",
            PhotoEntity.Supplier => "suppliers", PhotoEntity.User => "users",
            _ => throw new ValidationException("Choose a supported record for photos.")
        };
        // Read/put-away/restore historical photos of inactive parents as before; adding still
        // separately requires an active parent. No new archival-state policy is imposed here.
        if (Convert.ToInt64(_db.Scalar(connection, "SELECT COUNT(1) FROM " + table + " WHERE id=@id;", new { id = entityId })) == 0)
            throw new ValidationException("That photo record no longer exists.");
        return current;
    }

    /// <summary>Adding a photo still requires an active parent.</summary>
    private bool RecordExists(Microsoft.Data.Sqlite.SqliteConnection connection, string entity, int entityId)
    {
        var table = entity switch
        {
            PhotoEntity.Product => "products",
            PhotoEntity.Customer => "customers",
            PhotoEntity.Supplier => "suppliers",
            PhotoEntity.User => "users",
            _ => string.Empty
        };

        if (table.Length == 0)
        {
            return false;
        }

        // The table name is chosen from this file's own list, never from the caller's text, so the
        // string is safe to place in the SQL; the id stays a parameter.
        return Convert.ToInt32(_db.Scalar(connection,
            "SELECT COUNT(1) FROM " + table + " WHERE id = @id AND active = 1;",
            new { id = entityId }) ?? 0) > 0;
    }


}

/// <summary>Owner-only, read-only accounting of the photo folder (حصہ ۱۰). Counts are complete;
/// the name lists are capped at 200 entries each so a huge folder does not drown the report.</summary>
public sealed class PhotoFolderAudit
{
    public int ReferencedActive { get; init; }

    public int ReferencedHidden { get; init; }

    public int MissingCount => MissingFiles.Count;

    public int UnreferencedCount => UnreferencedFiles.Count;

    public IReadOnlyList<string> MissingFiles { get; init; } = new List<string>();

    public IReadOnlyList<string> UnreferencedFiles { get; init; } = new List<string>();

    public long UnreferencedBytes { get; init; }
}

/// <summary>One cover answer: which record, and the stored file name (null when it has no active photo).</summary>
internal sealed class CoverRow
{
    public int EntityId { get; set; }

    public string? FileName { get; set; }
}
