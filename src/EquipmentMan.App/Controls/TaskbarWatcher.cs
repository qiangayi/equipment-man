using System.Runtime.InteropServices;

namespace EquipmentMan.App;

/// <summary>
/// 隐藏的顶层窗口，只用来接收 Explorer 的 TaskbarCreated 广播。
/// 必须是顶层窗口——message-only 窗口收不到这种广播。
/// </summary>
internal sealed class TaskbarWatcher : NativeWindow
{
    private readonly int _message;
    private readonly Action _callback;

    public TaskbarWatcher(int message, Action callback)
    {
        _message = message;
        _callback = callback;
        CreateHandle(new CreateParams());
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int RegisterWindowMessage(string message);

    public void Dispose() => DestroyHandle();

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == _message)
        {
            try
            {
                _callback();
            }
            catch
            {
                // 广播回调失败不应该拖垮消息循环。
            }
        }

        base.WndProc(ref m);
    }
}
