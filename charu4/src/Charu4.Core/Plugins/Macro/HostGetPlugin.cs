using System.Net;
using System.Net.Sockets;

namespace Charu4.Core.Plugins.Macro;

/// <summary>旧 HostGet.dll: IP アドレスからホスト名を逆引きする。</summary>
public sealed class HostGetPlugin : IMacroPlugin
{
    public const string NotFound = "not found!";

    public string Name => "ホスト名逆引き";

    public IReadOnlyList<string> DllNames { get; } = new[] { "HostGet" };

    public string Description =>
        "引数の IP アドレスを DNS で逆引きしてホスト名に置き換えます。引けなかった場合は「" + NotFound + "」になります。\n" +
        "例: $PLUG-IN<.\\plugin\\HostGet.dll,$SEL>$PLUG-IN";

    public string Invoke(string argument, PluginContext context)
    {
        var text = argument.Trim();
        if (!IPAddress.TryParse(text, out var address))
        {
            return NotFound;
        }

        try
        {
            var name = Dns.GetHostEntry(address).HostName;
            if (string.IsNullOrEmpty(name) || IPAddress.TryParse(name, out _))
            {
                return NotFound;
            }
            return name;
        }
        catch (SocketException)
        {
            return NotFound;
        }
        catch (ArgumentException)
        {
            return NotFound;
        }
    }
}
