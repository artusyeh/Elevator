using System;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Elevator.Editor
{
    [InitializeOnLoad]
    internal sealed class McpConsoleNoiseFilter : ILogHandler
    {
        private const string InfoPrefix = "<b><color=#2EA3FF>MCP-FOR-UNITY</color></b>: ";
        private static readonly Regex StartupSummary = new Regex(
            @"\A\[StartupConfigRewrite\] refreshed [0-9]+ client config\(s\)\.\z",
            RegexOptions.CultureInvariant);
        private readonly ILogHandler downstream;

        static McpConsoleNoiseFilter()
        {
            if (Application.isBatchMode || AssetDatabase.IsAssetImportWorkerProcess())
                return;

            var logger = Debug.unityLogger;
            var filter = new McpConsoleNoiseFilter(logger.logHandler);
            logger.logHandler = filter;
            AssemblyReloadEvents.beforeAssemblyReload += filter.RestoreHandler;
        }

        private McpConsoleNoiseFilter(ILogHandler downstream) => this.downstream = downstream;

        public void LogFormat(LogType logType, Object context, string format, params object[] args)
        {
            if (logType == LogType.Log)
            {
                // Unity's Logger wraps Debug.Log(message) as LogFormat(..., "{0}", message).
                string message = args == null || args.Length == 0 ? format :
                    format == "{0}" && args.Length == 1 ? args[0] as string : null;

                if (message != null && message.StartsWith(InfoPrefix, StringComparison.Ordinal))
                {
                    string body = message.Substring(InfoPrefix.Length);
                    if (IsStartupNotice(body))
                        return;
                }
            }

            downstream.LogFormat(logType, context, format, args);
        }

        public void LogException(Exception exception, Object context) => downstream.LogException(exception, context);

        private static bool IsStartupNotice(string body) =>
            body == "Session connected" ||
            body == "Starting local HTTP server… (first run may take a minute while dependencies install)" ||
            body.StartsWith("Server ready on ", StringComparison.Ordinal) ||
            body.StartsWith("Cleaned stale build artifacts from: ", StringComparison.Ordinal) ||
            StartupSummary.IsMatch(body);

        private void RestoreHandler()
        {
            var logger = Debug.unityLogger;
            if (ReferenceEquals(logger.logHandler, this))
                logger.logHandler = downstream;
        }
    }
}
