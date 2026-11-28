using System;
using System.Collections.Generic;
using System.Web.Script.Serialization;

namespace AgentDock
{
    public class EngineTelemetry
    {
        public string id { get; set; }
        public string name { get; set; }
        public string shortName { get; set; }
        public bool available { get; set; }
        public string resolvedPath { get; set; }
        public string version { get; set; }
        public bool isRunning { get; set; }
        public string activeModel { get; set; }
        public int sessionsToday { get; set; }
        public int turnsToday { get; set; }
        public long inputTokensToday { get; set; }
        public long outputTokensToday { get; set; }
        public long cachedTokensToday { get; set; }
        public long tokens5h { get; set; }
        public long windowBudget5h { get; set; }
        public int quotaPercent { get; set; }
        public int resetSecondsLeft { get; set; }
        public string resetText { get; set; }
        public string lastActiveIso { get; set; }
        public string statusLabel { get; set; }
    }

    public class SessionMessage
    {
        public string role { get; set; }
        public string text { get; set; }
        public string timestamp { get; set; }
    }

    public class SessionSummary
    {
        public string id { get; set; }
        public string engine { get; set; }
        public string title { get; set; }
        public string cwd { get; set; }
        public string model { get; set; }
        public string updatedIso { get; set; }
        public long updatedUnixMs { get; set; }
        public int messageCount { get; set; }
        public long totalTokens { get; set; }
        public string preview { get; set; }
        public List<string> touchedFiles { get; set; }
        public List<string> keyMilestones { get; set; }
        public List<SessionMessage> recentMessages { get; set; }

        public SessionSummary()
        {
            touchedFiles = new List<string>();
            keyMilestones = new List<string>();
            recentMessages = new List<SessionMessage>();
        }
    }

    public class AppSettings
    {
        public bool dockVisible { get; set; }
        public bool dockTopMost { get; set; }
        public int dockX { get; set; }
        public int dockY { get; set; }
        public string workspaceDir { get; set; }
        public string uiSkin { get; set; }
        public int glassOpacity { get; set; }
        public string deepseekModel { get; set; }
        public string deepseekKeyProtected { get; set; }
        public Dictionary<string, long> budgets5h { get; set; }

        public AppSettings()
        {
            dockVisible = true;
            dockTopMost = true;
            dockX = -1;
            dockY = -1;
            workspaceDir = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            uiSkin = "liquid";
            glassOpacity = 26;
            deepseekModel = "deepseek-chat";
            deepseekKeyProtected = "";
            budgets5h = new Dictionary<string, long>();
            budgets5h["agy"] = 1200000L;
            budgets5h["claude"] = 800000L;
            budgets5h["codex"] = 1000000L;
            budgets5h["gemini"] = 1500000L;
            budgets5h["deepseek"] = 3000000L;
        }
    }

    public class DesktopSnapshot
    {
        public long generatedAtMs { get; set; }
        public string workspaceDir { get; set; }
        public string gitBranch { get; set; }
        public List<string> gitChangedFiles { get; set; }
        public bool startupEnabled { get; set; }
        public bool desktopShortcutExists { get; set; }
        public bool deepseekKeyConfigured { get; set; }
        public string deepseekModeLabel { get; set; }
        public List<EngineTelemetry> engines { get; set; }
        public List<SessionSummary> sessions { get; set; }
        public AppSettings settings { get; set; }

        public DesktopSnapshot()
        {
            gitChangedFiles = new List<string>();
            engines = new List<EngineTelemetry>();
            sessions = new List<SessionSummary>();
        }
    }

    public class RedactionResult
    {
        public string text { get; set; }
        public int count { get; set; }
        public int charCount { get; set; }
        public int milestoneCount { get; set; }
        public int touchedFileCount { get; set; }
    }
}
