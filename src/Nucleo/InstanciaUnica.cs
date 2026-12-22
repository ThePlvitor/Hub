using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text;

namespace Hub.Nucleo;

/// <summary>Garante um Hub só por pasta. Abrir de novo traz para a frente o que já está aberto.</summary>
public sealed class InstanciaUnica : IDisposable
{
    public const string Mostrar = "mostrar", Sair = "sair";
    readonly string nome = "Hub-" + Convert.ToHexString(SHA256.HashData(
        Encoding.UTF8.GetBytes(Environment.UserName + "|" + Sistema.Raiz.ToLowerInvariant())))[..16];
    readonly Mutex mutex;

    public InstanciaUnica()
    {
        mutex = new Mutex(false, nome);
        Primeira = Tomar(TimeSpan.Zero);
    }

    public bool Primeira { get; }

    bool Tomar(TimeSpan espera)
    {
        try { return mutex.WaitOne(espera); }
        catch (AbandonedMutexException) { return true; }
    }

    public void Enviar(string mensagem)
    {
        try
        {
            using var cano = new NamedPipeClientStream(".", nome, PipeDirection.Out);
            cano.Connect(3000);
            cano.Write(Encoding.UTF8.GetBytes(mensagem));
        }
        catch (Exception e) when (e is IOException or TimeoutException) { }
        // O instalador só pode trocar o Hub.exe depois que ele terminar.
        if (mensagem == Sair) Tomar(TimeSpan.FromSeconds(15));
    }

    public async Task Escutar(Action<string> aoReceber)
    {
        while (true)
        {
            try
            {
                await using var cano = new NamedPipeServerStream(nome, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
                await cano.WaitForConnectionAsync();
                using var leitor = new StreamReader(cano);
                aoReceber(await leitor.ReadToEndAsync());
            }
            catch (IOException) { await Task.Delay(500); }
        }
    }

    public void Dispose() => mutex.Dispose();
}
