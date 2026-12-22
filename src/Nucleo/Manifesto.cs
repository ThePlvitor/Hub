using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Hub.Nucleo;

public enum TipoApp { Servidor, Programa, Pagina, Incompleto }

/// <summary>O hub.json que fica na pasta de cada aplicativo e diz como abri-lo.</summary>
public sealed class Manifesto
{
    public const string NomeArquivo = "hub.json";

    static readonly JsonSerializerOptions Opcoes = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public string Nome { get; set; } = "";
    public string? Descricao { get; set; }
    /// <summary>Imagem PNG, JPG ou ICO, relativa à pasta do aplicativo.</summary>
    public string? Icone { get; set; }
    /// <summary>O que executar, a partir da pasta do aplicativo. Vazio para páginas e links.</summary>
    public string? Comando { get; set; }
    /// <summary>Endereço http(s) ou arquivo .html que aparece para a pessoa.</summary>
    public string? Endereco { get; set; }
    /// <summary>Abre em janela própria em vez de uma aba do navegador.</summary>
    public bool JanelaPropria { get; set; } = true;
    /// <summary>Liga o servidor assim que o Hub inicia.</summary>
    public bool IniciarComHub { get; set; }

    [JsonIgnore]
    public TipoApp Tipo => (string.IsNullOrWhiteSpace(Comando), string.IsNullOrWhiteSpace(Endereco)) switch
    {
        (false, false) => TipoApp.Servidor,
        (false, true) => TipoApp.Programa,
        (true, false) => TipoApp.Pagina,
        _ => TipoApp.Incompleto,
    };

    public static bool EhLink(string? endereco) =>
        Uri.TryCreate(endereco?.Trim(), UriKind.Absolute, out var u) && u.Scheme is "http" or "https";

    /// <summary>Mensagem do que está errado, ou null se dá para salvar.</summary>
    public string? Validar()
    {
        if (string.IsNullOrWhiteSpace(Nome)) return "Dê um nome ao aplicativo.";
        return Tipo switch
        {
            TipoApp.Incompleto => "Preencha o comando, o endereço ou os dois.",
            TipoApp.Servidor when !EhLink(Endereco) =>
                "Quando há um comando, o endereço precisa ser completo, como http://localhost:3000.",
            _ => null,
        };
    }

    public static Manifesto Ler(string arquivo) =>
        JsonSerializer.Deserialize<Manifesto>(File.ReadAllText(arquivo), Opcoes)
        ?? throw new JsonException("hub.json está vazio");

    public string ParaJson() => JsonSerializer.Serialize(this, Opcoes);

    public void Salvar(string pasta)
    {
        var destino = Path.Combine(pasta, NomeArquivo);
        File.WriteAllText(destino + ".tmp", ParaJson());
        File.Move(destino + ".tmp", destino, overwrite: true);
    }
}
