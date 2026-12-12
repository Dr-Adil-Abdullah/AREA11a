#!/usr/bin/env python3
"""Open product-history lifecycle source contract; not WPF execution. In-memory mutations only."""
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
FILES = {
    'state': 'dotnet/Area11.Core/Services/ProductHistoryLiveState.cs',
    'access': 'dotnet/Area11.Core/Services/ProductHistoryAccessService.cs',
    'vm': 'dotnet/Area11.Desktop/ViewModels/ProductHistoryViewModel.cs',
    'window': 'dotnet/Area11.Desktop/Views/ProductHistoryWindow.xaml.cs',
    'xaml': 'dotnet/Area11.Desktop/Views/ProductHistoryWindow.xaml',
    'app': 'dotnet/Area11.Desktop/AppServices.cs',
    'settings': 'dotnet/Area11.Desktop/ViewModels/SettingsViewModel.cs',
}


def contract(s):
    state, access, vm, window = (s[k] for k in ('state', 'access', 'vm', 'window'))
    clear = state.split('public void Clear()', 1)[1].split('public void RefreshAccess()', 1)[0]
    for token in ('_loaded = false;', 'ProfitVisible = CostVisible = false;', 'ProfitText = "hidden";',
                  'TotalsText = string.Empty;', 'row.CostKnown = false;', 'row.RatePaisa = row.LineTotalPaisa = 0;',
                  'row.ProfitPaisa = 0;', 'row.ProfitKnown = false;', 'Purchases.Clear();', 'Sales.Clear();', 'Changed?.Invoke();'):
        assert token in clear, 'complete cache clear: ' + token
    assert clear.index('ProfitVisible = CostVisible = false;') < clear.index('Purchases.Clear();'), 'flags before collection observers'
    refresh = state.split('public void RefreshAccess()', 1)[1]
    assert 'Clear();\n            var result = _load();' in refresh, 'scrub before failing reload'
    assert 'if (!access.Ok || access.Value is null)' in refresh and 'if (!result.Ok || result.Value is null)' in refresh, 'failed readers refuse'
    assert 'catch (Exception)\n        {\n            Clear();' in refresh, 'exception fail closed'
    assert 'if (!row.CostKnown) row.RatePaisa = row.LineTotalPaisa = 0;' in refresh, 'denied cache cost scrub'
    assert 'row.ProfitKnown = history.CanSeeProfit;' in refresh and 'if (!row.ProfitKnown) row.ProfitPaisa = 0;' in refresh, 'denied cache profit scrub'
    assert 'ProfitVisible == access.Value.CanSeeProfit && CostVisible == access.Value.CanSeeCost' in refresh, 'independent change detection'
    assert 'SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Products)' in access, 'fresh module/session/current reader'
    assert 'CostPolicy.CanSee(_permissions, _settings, reader)' in access and 'ProfitPolicy.CanSee(_permissions, _settings, reader)' in access, 'central independent gates'
    assert 'ReferenceEquals(services.CurrentUser, user)' in vm and 'services.CheckInteractiveSession()' in vm, 'origin/session/idle boundary'
    assert '_services.HistoryAccessChanged += AccessChanged;' in vm and '_services.HistoryAccessChanged -= AccessChanged;' in vm, 'local event lifetime'
    assert 'if (_watchingAccess) _history.RefreshAccess();' in vm and '_history.Clear();' in vm, 'inactive screen never reloads'
    assert 'BindingOperations.SetBinding(ProfitColumn, DataGridColumn.VisibilityProperty,' in window, 'detached-column explicit binding'
    assert 'Source = viewModel,' in window and 'nameof(ProductHistoryViewModel.ProfitVisible)' in window, 'exact source and property'
    assert 'FallbackValue = Visibility.Collapsed' in window and 'TargetNullValue = Visibility.Collapsed' in window, 'binding failure closed'
    assert 'x:Name="ProfitColumn"' in s['xaml'] and 'Visibility="Collapsed"' in s['xaml'], 'initial column closed'
    assert 'AncestorType=Window' not in s['xaml'], 'no detached ancestor lookup'
    for token in ('TimeSpan.FromSeconds(1)', 'DispatcherPriority.Normal', '_accessTimer.Stop();',
                  'Deactivated +=', 'Closed +=', 'Unloaded +=', 'Activated +=', 'Loaded +=',
                  'PreviewKeyDown +=', 'PreviewMouseDown +=', 'PreviewMouseWheel +=', 'PreviewTextInput +=',
                  '_viewModel.StopWatchingAccess();'):
        assert token in window, 'window lifecycle: ' + token
    assert 'if (!IsActive) return;' in window, 'never load an inactive window'
    assert 'CurrentUser = user;\n        _authenticationLost = false;\n        NotifyHistoryAccessChanged();' in s['app'], 'replacement login notification'
    assert s['settings'].count('_services.NotifyHistoryAccessChanged();') == 3, 'all three local writers'
    assert 'CurrentUser = null;\n        NotifyHistoryAccessChanged();' in s['app'], 'logout notification'
    assert '_authenticationLost = true;\n        NotifyHistoryAccessChanged();' in s['app'], 'lost authentication notification'


def main():
    sources = {key: (ROOT / path).read_text(encoding='utf-8') for key, path in FILES.items()}
    contract(sources)
    mutations = [
        ('state', 'ProfitVisible = CostVisible = false;', 'ProfitVisible = true;'),
        ('state', 'ProfitText = "hidden";', 'ProfitText = "old";'),
        ('state', 'TotalsText = string.Empty;', 'TotalsText = "old";'),
        ('state', 'row.CostKnown = false;', ''),
        ('state', 'row.RatePaisa = row.LineTotalPaisa = 0;', ''),
        ('state', 'row.ProfitPaisa = 0;', ''),
        ('state', 'Clear();\n            var result = _load();', 'var result = _load();'),
        ('state', 'catch (Exception)\n        {\n            Clear();', 'catch (Exception)\n        {'),
        ('state', 'if (!row.CostKnown) row.RatePaisa = row.LineTotalPaisa = 0;', ''),
        ('state', 'if (!row.ProfitKnown) row.ProfitPaisa = 0;', ''),
        ('state', 'row.ProfitKnown = false;', ''),
        ('access', 'SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Products)', 'user'),
        ('access', 'CostPolicy.CanSee(_permissions, _settings, reader)', 'true'),
        ('access', 'ProfitPolicy.CanSee(_permissions, _settings, reader)', 'true'),
        ('vm', 'ReferenceEquals(services.CurrentUser, user)', 'true'),
        ('vm', 'if (_watchingAccess) _history.RefreshAccess();', '_history.RefreshAccess();'),
        ('vm', '_services.HistoryAccessChanged -= AccessChanged;', ''),
        ('window', 'if (!IsActive) return;', ''),
        ('app', 'CurrentUser = user;\n        _authenticationLost = false;\n        NotifyHistoryAccessChanged();', 'CurrentUser = user;\n        _authenticationLost = false;'),
        ('window', 'Source = viewModel,', ''),
        ('window', 'FallbackValue = Visibility.Collapsed', 'FallbackValue = Visibility.Visible'),
        ('window', 'Deactivated +=', 'ContentRendered +='),
        ('window', 'TimeSpan.FromSeconds(1)', 'TimeSpan.FromSeconds(60)'),
        ('window', '_accessTimer.Stop();', ''),
        ('window', 'PreviewMouseDown +=', 'MouseDown +='),
        ('xaml', 'Visibility="Collapsed"', 'Visibility="Visible"'),
        ('settings', '_services.NotifyHistoryAccessChanged();', ''),
        ('app', 'CurrentUser = null;\n        NotifyHistoryAccessChanged();', 'CurrentUser = null;'),
    ]
    for key, old, new in mutations:
        assert old in sources[key], old
        changed = dict(sources); changed[key] = changed[key].replace(old, new, 1)
        try:
            contract(changed)
        except (AssertionError, IndexError):
            continue
        raise AssertionError('Mutation survived: ' + old)
    print(f'PASS product history live source contract; {len(mutations)} negative mutations rejected. NOT WPF/runtime proof.')


if __name__ == '__main__':
    main()
