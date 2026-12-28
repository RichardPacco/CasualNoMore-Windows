using System.Runtime.InteropServices;

namespace CasualNoMore;

/// <summary>Pede ao Windows para não apagar a tela: com o controle na mão, ele acha que a pessoa saiu.</summary>
sealed class ScreenGuard : IDisposable
{
    const uint Continuous = 0x80000000, DisplayRequired = 0x00000002;
    /// <summary>Os testes trocam, para não mexer na energia do computador.</summary>
    internal static Func<uint, uint> Ask = SetThreadExecutionState;

    public bool IsHolding { get; private set; }

    public void Hold(bool on)
    {
        if (on == IsHolding) return;
        IsHolding = on;
        Ask(on ? Continuous | DisplayRequired : Continuous);
    }

    public void Dispose() => Hold(false);

    [DllImport("kernel32.dll")]
    static extern uint SetThreadExecutionState(uint flags);
}
