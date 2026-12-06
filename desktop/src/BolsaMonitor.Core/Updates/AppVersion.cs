using System.Reflection;

namespace BolsaMonitor.Core.Updates;

/// <summary>
/// Versão do app no formato `major.minor.patch`, comparável e sem dependências.
///
/// O `AssemblyInformationalVersion` do .NET 8 vem com `+hash` do commit quando o
/// build é feito num repositório git; o parser corta o sufixo em vez de exigir
/// que o build desligue essa informação. Tag do GitHub (`v1.8.0`) passa pela
/// mesma função, então os dois lados nunca discordam sobre o que é "1.8.0".
/// </summary>
public readonly record struct AppVersion(int Major, int Minor, int Patch) : IComparable<AppVersion>
{
    /// <summary>Usada quando nada informa a versão — compara como a mais antiga.</summary>
    public static readonly AppVersion Unknown = new(0, 0, 0);

    private static readonly Lazy<AppVersion> CurrentVersion = new(
        () => FromAssembly(Assembly.GetEntryAssembly()),
        isThreadSafe: true);

    /// <summary>Versão do executável em execução.</summary>
    public static AppVersion Current => CurrentVersion.Value;

    /// <summary>
    /// Descobre a versão de um assembly: primeiro o `InformationalVersion` (o que
    /// o release anuncia), depois o `FileVersion` e, por último, o `Version`.
    /// </summary>
    public static AppVersion FromAssembly(Assembly? assembly)
    {
        if (assembly is null)
        {
            return Unknown;
        }

        var informational = assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion;

        if (TryParse(informational, out var version))
        {
            return version;
        }

        if (TryParse(assembly.GetCustomAttribute<AssemblyFileVersionAttribute>()?.Version, out version))
        {
            return version;
        }

        return TryParse(assembly.GetName().Version?.ToString(3), out version) ? version : Unknown;
    }

    /// <summary>
    /// Aceita `v1.8.0`, `1.8`, `1.8.0.0` e `1.8.0+abc123`. Devolve falso para
    /// texto vazio, para menos de dois números e para versão sem dígito algum.
    /// </summary>
    public static bool TryParse(string? text, out AppVersion version)
    {
        version = Unknown;

        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var span = text.Trim();

        if (span.StartsWith('v') || span.StartsWith('V'))
        {
            span = span[1..];
        }

        var end = 0;

        while (end < span.Length && (char.IsAsciiDigit(span[end]) || span[end] == '.'))
        {
            end++;
        }

        if (end == 0)
        {
            return false;
        }

        var numbers = span[..end].Split('.', StringSplitOptions.RemoveEmptyEntries);

        if (numbers.Length is < 2 or > 4)
        {
            return false;
        }

        if (!int.TryParse(numbers[0], out var major) || !int.TryParse(numbers[1], out var minor))
        {
            return false;
        }

        var patch = 0;

        if (numbers.Length >= 3 && !int.TryParse(numbers[2], out patch))
        {
            return false;
        }

        version = new AppVersion(major, minor, patch);

        return true;
    }

    public bool IsNewerThan(AppVersion other) => CompareTo(other) > 0;

    public int CompareTo(AppVersion other)
    {
        var major = Major.CompareTo(other.Major);

        if (major != 0)
        {
            return major;
        }

        var minor = Minor.CompareTo(other.Minor);

        return minor != 0 ? minor : Patch.CompareTo(other.Patch);
    }

    public static bool operator <(AppVersion left, AppVersion right) => left.CompareTo(right) < 0;

    public static bool operator >(AppVersion left, AppVersion right) => left.CompareTo(right) > 0;

    public override string ToString() => $"{Major}.{Minor}.{Patch}";
}
