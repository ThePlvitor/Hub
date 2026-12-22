using System.Text.Json;
using System.Text.RegularExpressions;

namespace Hub.Nucleo;

/// <summary>Descobre como abrir um projeto que ainda não tem hub.json.</summary>
public static partial class Detector
{
    static readonly string[] Icones =
    [
        "icon.png", "icone.png", "logo.png", "icon-512.png", "icon-192.png", "apple-touch-icon.png",
        "icon.ico", "favicon.png", "favicon.ico",
    ];
    static readonly string[] PastasDeIcone = ["", "public", "assets", "static", "img", "images", "src/assets"];

    [GeneratedRegex(@"(?:localhost|127\.0\.0\.1):(\d{2,5})")]
    private static partial Regex PortaNoEndereco();

    [GeneratedRegex(@"PORT\s*(?:\|\||\?\?)\s*(\d{2,5})")]
    private static partial Regex PortaPadrao();

    [GeneratedRegex(@"^node\s+(\S+)$")]
    private static partial Regex NodeDireto();

    public static Manifesto Detectar(string pasta)
    {
        var nome = Path.GetFileName(Path.TrimEndingDirectorySeparator(pasta));
        var m = new Manifesto { Nome = Capitalizar(nome), Icone = AcharIcone(pasta) };
        _ = TentarNode(pasta, m) || TentarExecutavel(pasta, nome, m) || TentarScript(pasta, m)
            || TentarPython(pasta, m) || TentarHtml(pasta, m);
        return m;
    }

    static bool TentarNode(string pasta, Manifesto m)
    {
        var arquivo = Path.Combine(pasta, "package.json");
        if (!File.Exists(arquivo)) return false;
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(arquivo));
            var raiz = doc.RootElement;
            if (Texto(raiz, "description") is { Length: > 0 } d) m.Descricao = d;
            if (!raiz.TryGetProperty("scripts", out var scripts)) return false;
            var script = Texto(scripts, "start") is not null ? "start" : Texto(scripts, "dev") is not null ? "dev" : null;
            if (script is null) return false;
            var linha = Texto(scripts, script)!.Trim();

            var fontes = new List<string> { linha };
            // Chamar o node direto evita uma camada de npm e cmd entre o Hub e o servidor.
            if (NodeDireto().Match(linha) is { Success: true } node)
            {
                m.Comando = linha;
                fontes.Add(LerInicio(Path.Combine(pasta, node.Groups[1].Value)));
            }
            else m.Comando = $"npm run {script}";

            fontes.AddRange(Directory.EnumerateFiles(pasta, "*.bat").Select(LerInicio));
            fontes.Add(LerInicio(Path.Combine(pasta, "README.md")));
            var padrao = linha.Contains("vite") ? "5173" : "3000";
            m.Endereco = $"http://localhost:{AcharPorta(fontes) ?? padrao}";
            return true;
        }
        catch (Exception e) when (e is JsonException or IOException or InvalidOperationException) { return false; }
    }

    static bool TentarExecutavel(string pasta, string nome, Manifesto m)
    {
        var exes = Directory.EnumerateFiles(pasta, "*.exe").Select(f => Path.GetFileName(f)!)
            .Where(f => !f.StartsWith("unins", StringComparison.OrdinalIgnoreCase)).ToList();
        var exe = exes.Find(f => Path.GetFileNameWithoutExtension(f).Equals(nome, StringComparison.OrdinalIgnoreCase))
            ?? (exes.Count == 1 ? exes[0] : null);
        return exe is not null && Comando(m, exe);
    }

    static bool TentarScript(string pasta, Manifesto m)
    {
        foreach (var n in new[] { "iniciar", "start", "run", "abrir" })
            foreach (var ext in new[] { ".bat", ".cmd" })
                if (File.Exists(Path.Combine(pasta, n + ext))) return Comando(m, n + ext);
        return false;
    }

    static bool TentarPython(string pasta, Manifesto m)
    {
        foreach (var n in new[] { "main.py", "app.py" })
            if (File.Exists(Path.Combine(pasta, n))) { m.Comando = $"python {n}"; return true; }
        return false;
    }

    static bool TentarHtml(string pasta, Manifesto m)
    {
        foreach (var n in new[] { "index.html", "dist/index.html", "public/index.html" })
            if (File.Exists(Path.Combine(pasta, n))) { m.Endereco = n; return true; }
        return false;
    }

    static bool Comando(Manifesto m, string arquivo)
    {
        m.Comando = arquivo.Contains(' ') ? $"\"{arquivo}\"" : arquivo;
        return true;
    }

    public static string? AcharIcone(string pasta)
    {
        foreach (var sub in PastasDeIcone)
            foreach (var nome in Icones)
            {
                var rel = sub == "" ? nome : $"{sub}/{nome}";
                if (File.Exists(Path.Combine(pasta, rel))) return rel;
            }
        return null;
    }

    static string? AcharPorta(List<string> fontes)
    {
        foreach (var regex in new[] { PortaPadrao(), PortaNoEndereco() })
            foreach (var texto in fontes)
                if (regex.Match(texto) is { Success: true } r) return r.Groups[1].Value;
        return null;
    }

    static string LerInicio(string arquivo)
    {
        if (!File.Exists(arquivo)) return "";
        using var leitor = new StreamReader(arquivo);
        var buffer = new char[64 * 1024];
        return new string(buffer, 0, leitor.ReadBlock(buffer));
    }

    static string? Texto(JsonElement e, string chave) =>
        e.TryGetProperty(chave, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    static string Capitalizar(string s) => s.Length == 0 ? s : char.ToUpper(s[0]) + s[1..].Replace('-', ' ').Replace('_', ' ');
}
