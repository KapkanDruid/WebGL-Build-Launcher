namespace UnityWebGlTestServer.Behaviors;

public sealed class UnityWebGlHtmlBehavior
{
    private const string LifecycleScript = """
        <script>
        (() => {
            const clientId = (window.crypto && "randomUUID" in window.crypto)
                ? window.crypto.randomUUID()
                : `${Date.now()}-${Math.random().toString(16).slice(2)}`;
            const sendJson = (url, payload) => {
                return fetch(url, {
                    method: "POST",
                    headers: { "Content-Type": "application/json" },
                    body: JSON.stringify(payload),
                    cache: "no-store",
                    keepalive: true
                }).catch(() => {});
            };

            const sendBeacon = (url, payload) => {
                const data = new Blob([JSON.stringify(payload)], { type: "application/json" });
                if (navigator.sendBeacon) {
                    navigator.sendBeacon(url, data);
                    return;
                }

                sendJson(url, payload);
            };

            sendJson("/client/open", { ClientId: clientId });
            const heartbeatId = window.setInterval(() => sendJson("/client/heartbeat", { ClientId: clientId }), 5000);

            window.addEventListener("beforeunload", () => {
                window.clearInterval(heartbeatId);
                sendBeacon("/client/close", { ClientId: clientId });
            });
        })();
        </script>
        """;

    public string InjectLifecycleScript(string htmlContent)
    {
        const string bodyClosingTag = "</body>";
        int bodyClosingTagIndex = htmlContent.LastIndexOf(bodyClosingTag, StringComparison.OrdinalIgnoreCase);
        if (bodyClosingTagIndex >= 0)
        {
            return htmlContent.Insert(bodyClosingTagIndex, LifecycleScript);
        }

        return htmlContent + LifecycleScript;
    }
}
