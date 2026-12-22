using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Hub.Nucleo;

/// <summary>
/// Um Job Object do Windows. Se o Hub cair, o Windows encerra os servidores junto,
/// em vez de deixá-los escondidos ocupando a porta.
/// </summary>
static class GrupoDeProcessos
{
    const int InformacaoEstendida = 9;
    const uint EncerrarAoFechar = 0x2000;
    static readonly IntPtr Grupo = Criar();

    public static void Incluir(Process p)
    {
        if (Grupo == IntPtr.Zero) return;
        try { AssignProcessToJobObject(Grupo, p.Handle); }
        catch (InvalidOperationException) { /* já terminou */ }
    }

    static IntPtr Criar()
    {
        if (!OperatingSystem.IsWindows()) return IntPtr.Zero;
        var grupo = CreateJobObject(IntPtr.Zero, null);
        var info = new LimitesEstendidos { Basicos = { LimitFlags = EncerrarAoFechar } };
        return SetInformationJobObject(grupo, InformacaoEstendida, ref info, Marshal.SizeOf<LimitesEstendidos>()) ? grupo : IntPtr.Zero;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct LimitesBasicos
    {
        public long PerProcessUserTimeLimit, PerJobUserTimeLimit;
        public uint LimitFlags;
        public nuint MinimumWorkingSetSize, MaximumWorkingSetSize;
        public uint ActiveProcessLimit;
        public nuint Affinity;
        public uint PriorityClass, SchedulingClass;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct LimitesEstendidos
    {
        public LimitesBasicos Basicos;
        public ulong ReadOps, WriteOps, OtherOps, ReadBytes, WriteBytes, OtherBytes;
        public nuint ProcessMemoryLimit, JobMemoryLimit, PeakProcessMemoryUsed, PeakJobMemoryUsed;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr CreateJobObject(IntPtr atributos, string? nome);
    [DllImport("kernel32.dll")]
    static extern bool SetInformationJobObject(IntPtr grupo, int classe, ref LimitesEstendidos info, int tamanho);
    [DllImport("kernel32.dll")]
    static extern bool AssignProcessToJobObject(IntPtr grupo, IntPtr processo);
}
