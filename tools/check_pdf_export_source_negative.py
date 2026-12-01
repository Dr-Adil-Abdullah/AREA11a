#!/usr/bin/env python3
"""PDF export safety source contracts and in-memory negative mutations.
Not a substitute for the Windows/public C# real-filesystem and fault tests.
"""
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def contract(code, flow):
    method = code.split('public ServiceResult<string> PreparePdf(', 1)[1].split('    /// <summary>Shop name', 1)[0]
    assert 'Guid.NewGuid()' in code and '_files.NewId().ToString("N")' in method, 'random suffix independent of clock'
    assert '"yyyyMMdd_HHmmss_fffffff\'Z\'", CultureInfo.InvariantCulture' in method, 'invariant timestamp'
    assert '_files.UtcNow.ToUniversalTime()' in method, 'explicit UTC'
    assert 'FileMode.CreateNew, FileAccess.Write, FileShare.None' in code, 'exclusive stage creation'
    assert 'File.Move(pendingPath, path, overwrite: false)' in code, 'no-replace final publication'
    assert 'file.Flush(flushToDisk: true)' in code, 'flush before publish'
    assert 'pendingPath = path + ".partial";' in method, 'unready extension'
    assert method.count('catch (IOException exception) when (IsNameCollision(exception))') == 2, 'only creation/publication collision retries'
    assert '(exception.HResult & 0xFFFF) is 80 or 183 or 17;' in method, 'exact existence errors only'
    assert 'private const int MaximumNameAttempts = 8;' in code and 'attempt < MaximumNameAttempts' in method, 'bounded collision attempts'
    assert 'ownsPending = true;' in method and 'if (ownsPending && pendingPath is not null)' in method, 'cleanup ownership guard'
    assert method.index('var content = PdfWriter.Write(') < method.index('_files.CreateNew(pendingPath)') < method.index('ownsPending = true;') < method.index('output.Write(content, 0, content.Length);') < method.index('_files.Flush(output);') < method.index('_files.Publish(pendingPath, path);') < method.index('ServiceResult<string>.Success(path)'), 'prepare/exclusive acquire/own/write/flush/close/publish/success order'
    assert '_files.Flush(output);\n                }\n                try' in method, 'close before publish'
    assert 'exception is UnauthorizedAccessException' in method and 'Check free disk space' in method, 'permission and disk errors visible'
    assert 'do not attach it.' in method and 'Incomplete PDF staging cleanup failed:' in method, 'failed cleanup visible and logged'
    assert '_log.Error("The PDF file could not be prepared;' in method, 'failure log'
    assert not any(token in method for token in ('File.WriteAllBytes', 'FileMode.Create,', 'File.Exists(', '_files.Delete(path)', 'overwrite: true')), 'no destructive/preflight fallback'
    refusal = flow.split('if (!pdf.Ok || string.IsNullOrWhiteSpace(pdf.Value))', 1)[1].split('pdfPath = pdf.Value;', 1)[0]
    assert 'return (false, pdf.Error' in refusal, 'failed export must prevent opening WhatsApp'


def main():
    code = (ROOT / 'dotnet/Area11.Core/Services/WhatsAppService.cs').read_text(encoding='utf-8')
    flow = (ROOT / 'dotnet/Area11.Desktop/WhatsAppFlow.cs').read_text(encoding='utf-8')
    contract(code, flow)
    mutations = [
        ('Guid.NewGuid()', 'Guid.Empty'),
        ('_files.NewId().ToString("N")', '"fixed"'),
        ('_files.UtcNow.ToUniversalTime()', '_files.UtcNow'),
        ('CultureInfo.InvariantCulture', 'CultureInfo.CurrentCulture'),
        ('FileMode.CreateNew', 'FileMode.Create'),
        ('overwrite: false', 'overwrite: true'),
        ('file.Flush(flushToDisk: true)', 'file.Flush()'),
        ('pendingPath = path + ".partial";', 'pendingPath = path;'),
        ('MaximumNameAttempts = 8', 'MaximumNameAttempts = int.MaxValue'),
        ('when (IsNameCollision(exception))', 'when (true)'),
        ('is 80 or 183 or 17', 'is 80 or 183 or 17 or 112'),
        ('ownsPending = true;', 'ownsPending = false;'),
        ('if (ownsPending && pendingPath is not null)', 'if (pendingPath is not null)'),
        ('output.Write(content, 0, content.Length);', ''),
        ('_files.Publish(pendingPath, path);', ''),
        ('do not attach it.', ''),
        ('exception is UnauthorizedAccessException', 'false'),
    ]
    for old, new in mutations:
        assert old in code, old
        try:
            contract(code.replace(old, new, 1), flow)
        except (AssertionError, IndexError, ValueError):
            continue
        raise AssertionError('Mutation survived: ' + old)
    print(f'PASS PDF export source contract; {len(mutations)} in-memory negative mutations rejected. Not runtime proof.')


if __name__ == '__main__':
    main()
