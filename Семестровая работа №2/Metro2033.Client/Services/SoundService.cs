using Microsoft.JSInterop;

namespace Metro2033.Client.Services;

/// <summary>
/// Синтезированные эффекты WebView (без внешних файлов). Каждый звук привязан
/// к видимому игровому событию; один переключатель в шапке глушит всё сразу.
/// </summary>
public sealed class SoundService
{
    private readonly IJSRuntime _js;
    private bool _initialized;

    public SoundService(IJSRuntime js) => _js = js;

    public bool Enabled { get; private set; } = true;

    public async Task InitAsync()
    {
        if (_initialized) return;
        _initialized = true;
        await Safe(() => _js.InvokeVoidAsync("metroAudio.init", Enabled));
    }

    public async Task ToggleAsync()
    {
        Enabled = !Enabled;
        await Safe(() => _js.InvokeVoidAsync("metroAudio.setEnabled", Enabled));
        if (Enabled) Play("ui");
    }

    public void Play(string name) => _ = Safe(() => _js.InvokeVoidAsync("metroAudio.play", name));

    private async Task Safe(Func<ValueTask> action)
    {
        try { await action(); }
        catch (JSException) { }
        catch (InvalidOperationException) { }
        catch (TaskCanceledException) { }
    }
}