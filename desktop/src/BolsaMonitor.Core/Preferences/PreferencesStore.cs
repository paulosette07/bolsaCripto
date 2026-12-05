using System.Text.Json;

using BolsaMonitor.Core.Models;

namespace BolsaMonitor.Core.Preferences;

/// <summary>
/// Preferências do app gravadas no disco do usuário, por conta.
///
/// A web guarda a moeda de exibição em cookie (`bm-display-currency`); o desktop
/// não tem cookie, então guarda em
/// <c>%APPDATA%\BolsaMonitor\preferences.json</c>, com uma entrada por e-mail.
/// A semântica é a mesma das duas interfaces: preferência **do cliente**, não do
/// servidor — trocar de navegador ou de PC não muda a escolha do outro.
///
/// O arquivo é lido de forma tolerante: se estiver corrompido, é ignorado e a
/// próxima gravação o recria. Uma preferência perdida não pode impedir o app de
/// abrir.
/// </summary>
public sealed class PreferencesStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly string _filePath;
    private readonly object _gate = new();

    /// <summary>Usa o caminho padrão em `%APPDATA%`.</summary>
    public PreferencesStore()
        : this(DefaultFilePath())
    {
    }

    /// <summary>Caminho explícito — usado pelos testes.</summary>
    public PreferencesStore(string filePath)
    {
        _filePath = filePath;
    }

    /// <summary>Caminho absoluto do arquivo em uso.</summary>
    public string FilePath => _filePath;

    /// <summary>
    /// Moeda de exibição da cripto para a conta informada.
    /// `Brl` é o padrão — é a moeda em que a B3 negocia e a que o app sempre usa
    /// quando o usuário nunca abriu Configurações.
    /// </summary>
    public DisplayCurrency GetCurrency(string? userKey)
    {
        var preferences = Read();
        var key = NormalizeKey(userKey);

        return preferences.Entries.TryGetValue(key, out var entry)
            ? DisplayCurrencyExtensions.FromCode(entry.DisplayCurrency)
            : DisplayCurrency.Brl;
    }

    /// <summary>Grava a escolha. Erro de disco é engolido: a sessão continua com a moeda em memória.</summary>
    public void SetCurrency(string? userKey, DisplayCurrency currency)
    {
        lock (_gate)
        {
            var preferences = Read();
            var key = NormalizeKey(userKey);

            preferences.Entries[key] = ReadEntry(preferences, key) with { DisplayCurrency = currency.ToCode() };

            TryWrite(preferences);
        }
    }

    /// <summary>
    /// Menu lateral retraído para a conta informada. `false` é o padrão: quem
    /// nunca recolheu o menu vê a barra completa.
    /// </summary>
    public bool GetSidebarCollapsed(string? userKey)
    {
        var preferences = Read();
        var key = NormalizeKey(userKey);

        return preferences.Entries.TryGetValue(key, out var entry) && entry.SidebarCollapsed == true;
    }

    /// <summary>Grava o estado do menu lateral. Erro de disco não interrompe a sessão.</summary>
    public void SetSidebarCollapsed(string? userKey, bool collapsed)
    {
        lock (_gate)
        {
            var preferences = Read();
            var key = NormalizeKey(userKey);

            preferences.Entries[key] = ReadEntry(preferences, key) with { SidebarCollapsed = collapsed };

            TryWrite(preferences);
        }
    }

    /// <summary>Entrada da conta, criada vazia quando ainda não existe.</summary>
    private static PreferenceEntry ReadEntry(PreferenceFile preferences, string key) =>
        preferences.Entries.TryGetValue(key, out var entry) ? entry : new PreferenceEntry(null, null);

    /// <summary>`%APPDATA%\BolsaMonitor\preferences.json`.</summary>
    public static string DefaultFilePath() =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "BolsaMonitor",
            "preferences.json");

    /// <summary>
    /// Chave da conta: e-mail em minúsculas. Sem sessão (modo demo) vira
    /// `local`, para a escolha sobreviver a fechar e abrir o app.
    /// </summary>
    private static string NormalizeKey(string? userKey) =>
        string.IsNullOrWhiteSpace(userKey) ? "local" : userKey.Trim().ToLowerInvariant();

    private PreferenceFile Read()
    {
        try
        {
            if (!File.Exists(_filePath))
            {
                return new PreferenceFile();
            }

            var json = File.ReadAllText(_filePath);

            if (string.IsNullOrWhiteSpace(json))
            {
                return new PreferenceFile();
            }

            var parsed = JsonSerializer.Deserialize<PreferenceFile>(json, SerializerOptions);

            // `Entries` nulo em arquivo editado à mão: recomeça em vez de estourar.
            return parsed?.Entries is null ? new PreferenceFile() : parsed;
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return new PreferenceFile();
        }
    }

    private void TryWrite(PreferenceFile preferences)
    {
        try
        {
            var directory = Path.GetDirectoryName(_filePath);

            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(_filePath, JsonSerializer.Serialize(preferences, SerializerOptions));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Disco cheio ou perfil somente leitura: a preferência vale para esta
            // execução e o app segue funcionando.
        }
    }

    /// <summary>
    /// Formato: `{ "entries": { "email": { "displayCurrency": "USD", "sidebarCollapsed": true } } }`.
    /// Campos ausentes caem no padrão: moeda `Brl` e menu aberto.
    /// </summary>
    private sealed class PreferenceFile
    {
        public Dictionary<string, PreferenceEntry> Entries { get; set; } =
            new(StringComparer.OrdinalIgnoreCase);
    }

    private sealed record PreferenceEntry(string? DisplayCurrency, bool? SidebarCollapsed);
}
