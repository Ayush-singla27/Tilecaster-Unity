// Forces MCP for Unity into stdio mode (what the Claude desktop app uses)
// and starts the bridge every time the editor loads or recompiles.
using MCPForUnity.Editor.Services.Transport.Transports;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class McpStdioAutoStart
{
    static McpStdioAutoStart()
    {
        EditorApplication.delayCall += () =>
        {
            try
            {
                EditorPrefs.SetBool("MCPForUnity.UseHttpTransport", false);
                if (!StdioBridgeHost.IsRunning)
                {
                    StdioBridgeHost.StartAutoConnect();
                    Debug.Log("[McpStdioAutoStart] Stdio bridge started on port " + StdioBridgeHost.GetCurrentPort());
                }
            }
            catch (System.Exception e) { Debug.LogWarning("[McpStdioAutoStart] " + e.Message); }
        };
    }
}
