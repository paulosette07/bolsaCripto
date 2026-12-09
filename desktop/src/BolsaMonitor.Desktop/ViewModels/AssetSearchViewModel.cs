using System.Collections.ObjectModel;

using BolsaMonitor.Core.Market;
using BolsaMonitor.Core.Models;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BolsaMonitor.Desktop.ViewModels;

/// <summary>Item exibido no dropdown de busca de ativos.</summary>
public sealed partial class AssetSearchItem : ObservableObject
{
    public AssetSearchItem(AssetSearchResult result)
    {
        Result = result;
    }

    public AssetSearchResult Result { get; }

    public string Ticker => Result.Ticker;

    public string Name => Result.Name;

    public string TypeLabel => Result.AssetType == AssetType.Crypto ? "Cripto" : "B3";

    public string Monogram => Result.Ticker.Length >= 2 ? Result.Ticker[..2] : Result.Ticker;

    [ObservableProperty]
    private bool _isHighlighted;
}

/// <summary>
/// Autocomplete reutilizável de ativos (B3 + cripto).
///
/// Compartilhado por Mercado, Alertas e Carteira para que digitar em qualquer
/// campo de ativo abra as sugestões logo abaixo do campo, como na versão web.
/// </summary>
public sealed partial class AssetSearchViewModel : ObservableObject
{
    private const int DebounceMilliseconds = 250;
    private const int MinQueryLength = 2;

    private readonly IMarketService _market;
    private readonly Action<AssetSearchResult> _onSelected;
    private readonly Action? _onUserTyped;

    private CancellationTokenSource? _searchCts;
    private bool _suppressSearch;
    private string _lastSearchedTerm = string.Empty;
    private int _highlightedIndex = -1;
    private bool _userMovedHighlight;

    public AssetSearchViewModel(
        IMarketService market,
        Action<AssetSearchResult> onSelected,
        Action? onUserTyped = null)
    {
        _market = market;
        _onSelected = onSelected;
        _onUserTyped = onUserTyped;
    }

    public ObservableCollection<AssetSearchItem> Suggestions { get; } = new();

    [ObservableProperty]
    private string _query = string.Empty;

    [ObservableProperty]
    private bool _isOpen;

    [ObservableProperty]
    private bool _isSearching;

    [ObservableProperty]
    private bool _hasNoResults;

    public bool IsEmpty => string.IsNullOrWhiteSpace(Query);

    public bool HasSuggestions => Suggestions.Count > 0;

    public bool ShowClearButton => !IsEmpty && !IsSearching;

    public bool ShowPopup => IsOpen && (IsSearching || HasSuggestions || HasNoResults);

    public bool ShowSearchingRow => IsSearching && !HasSuggestions;

    public bool ShowEmptyRow => HasNoResults && !IsSearching && !HasSuggestions;

    partial void OnQueryChanged(string value)
    {
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(ShowClearButton));

        if (_suppressSearch)
        {
            return;
        }

        _onUserTyped?.Invoke();
        CancelPendingSearch();

        var trimmed = value.Trim();

        if (trimmed.Length < MinQueryLength)
        {
            ClearResults(closePopup: true);

            return;
        }

        _searchCts = new CancellationTokenSource();
        _ = SearchDebouncedAsync(trimmed, _searchCts.Token);
    }

    partial void OnIsOpenChanged(bool value) => NotifyPopupState();

    partial void OnIsSearchingChanged(bool value)
    {
        OnPropertyChanged(nameof(ShowClearButton));
        NotifyPopupState();
    }

    partial void OnHasNoResultsChanged(bool value) => NotifyPopupState();

    /// <summary>Atualiza o texto sem disparar nova busca (usado ao selecionar ou limpar o formulário).</summary>
    public void SetQuerySilently(string value)
    {
        CancelPendingSearch();
        ClearResults(closePopup: true);

        _suppressSearch = true;

        try
        {
            Query = value;
        }
        finally
        {
            _suppressSearch = false;
        }
    }

    [RelayCommand]
    public void Clear()
    {
        SetQuerySilently(string.Empty);
        _onUserTyped?.Invoke();
    }

    [RelayCommand]
    public void SelectItem(AssetSearchItem? item)
    {
        if (item is null)
        {
            return;
        }

        SetQuerySilently(item.Result.Ticker);
        _onSelected(item.Result);
    }

    /// <summary>Seleciona o item destacado (ou o primeiro) ao pressionar Enter com a lista aberta.</summary>
    public bool SelectHighlightedOrFirst()
    {
        if (!IsOpen || Suggestions.Count == 0)
        {
            return false;
        }

        var index = _highlightedIndex >= 0 && _highlightedIndex < Suggestions.Count
            ? _highlightedIndex
            : 0;

        SelectItem(Suggestions[index]);

        return true;
    }

    public void MoveHighlight(int delta)
    {
        if (!IsOpen || Suggestions.Count == 0)
        {
            return;
        }

        var next = _highlightedIndex < 0
            ? (delta > 0 ? 0 : Suggestions.Count - 1)
            : (_highlightedIndex + delta + Suggestions.Count) % Suggestions.Count;

        SetHighlight(next, fromUser: true);
    }

    public void Close() => IsOpen = false;

    public void ReopenIfRelevant()
    {
        if (Query.Trim().Length >= MinQueryLength && (HasSuggestions || HasNoResults))
        {
            IsOpen = true;
        }
    }

    /// <summary>
    /// Resolve o melhor ativo para o texto atual (usado pelo botão Buscar / Enter
    /// no Mercado quando o usuário não clicou numa sugestão antes).
    /// </summary>
    public async Task<AssetSearchResult?> ResolveBestMatchAsync(CancellationToken cancellationToken = default)
    {
        var term = Query.Trim();

        if (term.Length < MinQueryLength)
        {
            return null;
        }

        CancelPendingSearch();

        if (Suggestions.Count > 0 &&
            string.Equals(_lastSearchedTerm, term, StringComparison.OrdinalIgnoreCase))
        {
            var chosen = _userMovedHighlight && _highlightedIndex >= 0 && _highlightedIndex < Suggestions.Count
                ? Suggestions[_highlightedIndex].Result
                : PickBestMatch(Suggestions.Select(item => item.Result), term);

            if (chosen is not null)
            {
                SetQuerySilently(chosen.Ticker);

                return chosen;
            }
        }

        IsSearching = true;
        HasNoResults = false;
        IsOpen = true;

        try
        {
            var results = await _market.SearchAsync(term, cancellationToken).ConfigureAwait(true);

            _lastSearchedTerm = term;
            var best = PickBestMatch(results, term);

            if (best is not null)
            {
                SetQuerySilently(best.Ticker);

                return best;
            }

            ApplyResults(results);

            return null;
        }
        finally
        {
            IsSearching = false;
        }
    }

    private async Task SearchDebouncedAsync(string term, CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(DebounceMilliseconds, cancellationToken).ConfigureAwait(true);

            IsSearching = true;
            HasNoResults = false;
            IsOpen = true;

            var results = await _market.SearchAsync(term, cancellationToken).ConfigureAwait(true);

            cancellationToken.ThrowIfCancellationRequested();

            _lastSearchedTerm = term;
            ApplyResults(results);
        }
        catch (OperationCanceledException)
        {
            // Usuário continuou digitando: a consulta seguinte substitui esta.
        }
        catch
        {
            if (!cancellationToken.IsCancellationRequested)
            {
                ApplyResults(Array.Empty<AssetSearchResult>());
            }
        }
        finally
        {
            if (!cancellationToken.IsCancellationRequested)
            {
                IsSearching = false;
            }
        }
    }

    private void ApplyResults(IReadOnlyList<AssetSearchResult> results)
    {
        Suggestions.Clear();

        foreach (var result in results)
        {
            Suggestions.Add(new AssetSearchItem(result));
        }

        _highlightedIndex = -1;
        _userMovedHighlight = false;

        if (Suggestions.Count > 0)
        {
            SetHighlight(0, fromUser: false);
        }

        HasNoResults = Suggestions.Count == 0;
        IsOpen = true;
        OnPropertyChanged(nameof(HasSuggestions));
        NotifyPopupState();
    }

    private void ClearResults(bool closePopup)
    {
        Suggestions.Clear();
        _lastSearchedTerm = string.Empty;
        _highlightedIndex = -1;
        _userMovedHighlight = false;
        IsSearching = false;
        HasNoResults = false;

        if (closePopup)
        {
            IsOpen = false;
        }

        OnPropertyChanged(nameof(HasSuggestions));
        NotifyPopupState();
    }

    private void SetHighlight(int index, bool fromUser)
    {
        if (_highlightedIndex >= 0 && _highlightedIndex < Suggestions.Count)
        {
            Suggestions[_highlightedIndex].IsHighlighted = false;
        }

        _highlightedIndex = index;
        _userMovedHighlight = fromUser;

        if (_highlightedIndex >= 0 && _highlightedIndex < Suggestions.Count)
        {
            Suggestions[_highlightedIndex].IsHighlighted = true;
        }
    }

    private void CancelPendingSearch()
    {
        _searchCts?.Cancel();
        _searchCts?.Dispose();
        _searchCts = null;
    }

    private void NotifyPopupState()
    {
        OnPropertyChanged(nameof(ShowPopup));
        OnPropertyChanged(nameof(ShowSearchingRow));
        OnPropertyChanged(nameof(ShowEmptyRow));
    }

    private static AssetSearchResult? PickBestMatch(IEnumerable<AssetSearchResult> results, string term)
    {
        AssetSearchResult? first = null;

        foreach (var result in results)
        {
            first ??= result;

            if (string.Equals(result.Ticker, term, StringComparison.OrdinalIgnoreCase))
            {
                return result;
            }
        }

        return first;
    }
}
