using System.Text.Json;

namespace PopupHost;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();

        if (args.Length < 1) return;

        try
        {
            var json = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(args[0]));
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var appName = root.GetProperty("appName").GetString() ?? "";
            var delay = root.GetProperty("delay").GetInt32();
            var message = root.GetProperty("message").GetString() ?? $"{appName} time limit reached!";
            var proc = root.TryGetProperty("proc", out var p) ? p.GetString() ?? "" : "";
            var reason = root.TryGetProperty("reason", out var r) ? r.GetString() ?? "" : "";
            var detail = root.TryGetProperty("detail", out var d) ? d.GetString() ?? "" : "";
            var closingTemplate = root.TryGetProperty("closingTemplate", out var ct)
                ? ct.GetString() ?? "Closing {app} in {seconds} seconds..."
                : "Closing {app} in {seconds} seconds...";
            var closedTemplate = root.TryGetProperty("closedTemplate", out var cl)
                ? cl.GetString() ?? "{app} was closed."
                : "{app} was closed.";
            var closingNowText = root.TryGetProperty("closingNowText", out var cn)
                ? cn.GetString() ?? "Closing..."
                : "Closing...";
            var okText = root.TryGetProperty("okText", out var ok)
                ? ok.GetString() ?? "Understood"
                : "Understood";
            MoreTimeOptions? moreTime = null;
            if (root.TryGetProperty("moreTime", out var mt) && mt.ValueKind == JsonValueKind.Object)
            {
                string Text(string name, string fallback) =>
                    mt.TryGetProperty(name, out var v) ? v.GetString() ?? fallback : fallback;
                moreTime = new MoreTimeOptions(
                    mt.TryGetProperty("canAsk", out var ca) && ca.ValueKind == JsonValueKind.True,
                    Text("askText", "Ask my parent for more time"),
                    Text("askSentText", "Request sent to your parent"),
                    Text("parentHereText", "My parent is here"),
                    Text("dashboardUrl", ""));
            }

            Application.Run(new WarningPopup(
                appName,
                delay,
                message,
                proc,
                reason,
                detail,
                closingTemplate,
                closedTemplate,
                closingNowText,
                okText,
                moreTime));
        }
        catch (Exception ex)
        {
            try
            {
                File.AppendAllText(
                    Path.Combine(Path.GetTempPath(), "SystemHelper_popup_error.log"),
                    $"{DateTime.Now}: {ex}{Environment.NewLine}");
            }
            catch { }
        }
    }
}
