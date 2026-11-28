using System;
using PromptPlusLibrary;

namespace WitchyBND.Services;

public class SilentOutputService : IOutputService
{
    public object ConsoleWriterLock { get; } = new();

    // Emit plain text through redirected pipes unless the caller requests --silent.
    public void WriteLine(string? value = null, Style? style = null, bool clearrestofline = true)
    {
        if (!Configuration.Active.Silent)
            Console.WriteLine(value);
    }

    public void WriteError(string? value = null, Style? style = null, bool clearrestofline = true)
    {
        if (!Configuration.Active.Silent)
            Console.Error.WriteLine(value);
    }

    public void DoubleDash(string value, DashOptions dashOptions = DashOptions.AsciiSingleBorder, int extralines = 0,
        Style? style = null)
    {
        WriteLine(value);
    }

    public ISelectControl<T> Select<T>(string prompt, string? description = null)
    {
        throw new NotImplementedException();
    }

    public void Clear()
    {
        return;
    }

    public IDisposable EscapeColorTokens()
    {
        throw new NotImplementedException();
    }

    public IKeyPressControl Confirm(string prompt, Action<IControlOptions>? opt = null)
    {
        throw new NotImplementedException();
    }

    public void SingleDash(string value, DashOptions dashOptions = DashOptions.AsciiSingleBorder, int extralines = 0,
        Style? style = null)
    {
        WriteLine(value);
    }

    public IInputControl Input(string prompt, Action<IControlOptions>? opt = null)
    {
        throw new NotImplementedException();
    }

    public IKeyPressControl KeyPress()
    {
        throw new NotImplementedException();
    }

    public IKeyPressControl KeyPress(string prompt, Action<IControlOptions>? opt = null)
    {
        throw new NotImplementedException();
    }

    public ConsoleKeyInfo ReadKey(bool intercept = false)
    {
        throw new NotImplementedException();
    }
}
