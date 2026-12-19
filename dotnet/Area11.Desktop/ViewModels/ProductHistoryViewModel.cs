using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Text;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;

namespace Area11.Desktop.ViewModels;

/// <summary>
/// Portion 13: the life story of one medicine on the screen. Every purchase (when, from whom, how
/// much, at what rate) and every sale (when, on which bill, to whom) - oldest first, rates as they
/// were on the day. The profit column shows only behind the same gate as every other margin.
///
/// No rule lives here: <c>ProductHistoryService</c> decides what may be seen and builds the paper,
/// the CSV and the WhatsApp file; this class carries the two lists and the four buttons.
/// </summary>
public sealed class ProductHistoryViewModel : ObservableObject
{
    private readonly AppServices _services;
    private readonly User _user;
    private readonly int _productId;

    private readonly ProductHistoryLiveState _history;
    private bool _watchingAccess;
    private bool _accessError;
    private string _statusText = string.Empty;
    private bool _isStatusError;

    public ProductHistoryViewModel(AppServices services, User user, int productId, string productName)
    {
        _services = services;
        _user = user;
        _productId = productId;

        ProductName = productName;
        Title = "History - " + productName;

        PrintWindowsCommand = new RelayCommand(PrintWindows);
        PrintCommand = new RelayCommand(Print);
        WhatsAppCommand = new RelayCommand(SendOnWhatsApp);
        SaveCsvCommand = new RelayCommand(SaveCsv);

        var access = new ProductHistoryAccessService(services.Database, services.Permissions, services.Settings);
        _history = new ProductHistoryLiveState(() =>
        {
            if (!ReferenceEquals(services.CurrentUser, user) || !services.CheckInteractiveSession())
                return ServiceResult<ProductHistoryAccess>.Fail("Sign in again before reading history.");
            return access.Read(user);
        }, () => services.ProductHistory.Load(user, productId));
        _history.Changed += HistoryChanged;
    }

    /// <summary>The window title carries the shop's app name (v0.69.0, de-workshop).</summary>
    public string WindowTitle => AppDisplayName + " — " + Title;

    private string AppDisplayName
    {
        get
        {
            var name = _services.Settings.GetString("brand.appName").Trim();
            return name.Length == 0 ? "Area11" : name;
        }
    }

    public string Title { get; }

    public string ProductName { get; }

    public ObservableCollection<ProductPurchaseRow> Purchases => _history.Purchases;

    public ObservableCollection<ProductSaleRow> Sales => _history.Sales;

    public string TotalsText => _history.TotalsText;

    public string ProfitText => _history.ProfitText;

    public bool ProfitVisible => _history.ProfitVisible;

    public RelayCommand PrintWindowsCommand { get; }

    public RelayCommand PrintCommand { get; }

    public RelayCommand WhatsAppCommand { get; }

    public RelayCommand SaveCsvCommand { get; }

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    public bool IsStatusError
    {
        get => _isStatusError;
        private set => SetProperty(ref _isStatusError, value);
    }

    public void StartWatchingAccess()
    {
        if (!_watchingAccess)
        {
            _services.HistoryAccessChanged += AccessChanged;
            _watchingAccess = true;
        }
        RefreshAccess();
    }

    public void StopWatchingAccess()
    {
        if (_watchingAccess) _services.HistoryAccessChanged -= AccessChanged;
        _watchingAccess = false;
        ClearSensitiveData();
    }

    public void ClearSensitiveData() => _history.Clear();

    public void RefreshAccess()
    {
        if (_watchingAccess) _history.RefreshAccess();
    }

    private void PrintWindows()
    {
        var printed = WindowsExternalDocumentDoor.Product(_services, _user, _productId);
        SetStatus(printed.Ok ? "Print preview closed." : printed.Error ?? "Windows printing did not finish.", !printed.Ok);
    }

    private void AccessChanged()
    {
        // Revoke first even when the subsequent verification/read fails.
        ClearSensitiveData();
        RefreshAccess();
    }

    private void HistoryChanged()
    {
        OnPropertyChanged(nameof(TotalsText));
        OnPropertyChanged(nameof(ProfitText));
        OnPropertyChanged(nameof(ProfitVisible));
        if (_history.Error.Length > 0)
        {
            _accessError = true;
            SetStatus(_history.Error, true);
        }
        else if (_accessError)
        {
            _accessError = false;
            SetStatus(string.Empty, false);
        }
    }

    private void Print()
    {
        var result = ExternalDocumentDoor.Product(_services, _user, _productId, share: false);
        SetStatus(result.Message, !result.Ok);
    }

    private void SendOnWhatsApp()
    {
        var result = ExternalDocumentDoor.Product(_services, _user, _productId, share: true);
        SetStatus(result.Message, !result.Ok);
    }

    /// <summary>The story as a CSV file, the Audit precedent: BOM so Excel reads every name.</summary>
    private void SaveCsv()
    {
        var period = ExternalDocumentDoor.ChoosePeriod();
        if (period is null) { SetStatus("Cancelled. No file was saved.", false); return; }
        var data = _services.ExternalDocuments.Product(_user, _productId, period, csv: true);
        if (!data.Ok || data.Value is null)
        {
            SetStatus(data.Error ?? "The external history CSV could not be prepared.", true);
            return;
        }

        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Save the history",
            FileName = "Area11-history-" + Clock.Today() + ".csv",
            DefaultExt = ".csv",
            Filter = "CSV file (*.csv)|*.csv|All files (*.*)|*.*",
            AddExtension = true,
            OverwritePrompt = true
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            data = _services.ExternalDocuments.Product(_user, _productId, period, csv: true);
            if (!data.Ok || data.Value is null)
            {
                SetStatus(data.Error ?? "The external history CSV could not be prepared.", true);
                return;
            }
            File.WriteAllText(dialog.FileName, Area11.Core.Services.ExternalDocumentService.ProductCsv(data.Value), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

            IsStatusError = false;
            StatusText = data.Value.Entries.Count.ToString(CultureInfo.InvariantCulture)
                + " line(s) saved to " + dialog.FileName;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            SetStatus("The file could not be saved (" + exception.Message + ").", true);
        }
    }

    private void SetStatus(string text, bool isError)
    {
        StatusText = text;
        IsStatusError = isError;
    }
}
