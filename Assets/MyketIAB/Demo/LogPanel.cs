using UnityEngine;
using System;
using System.Collections.Generic;

#if UNITY_ANDROID

public class LogPanel
{
    private struct LogEntry
    {
        public string message;
        public LogType type;
        public string timestamp;
    }

    private readonly List<LogEntry> logs = new List<LogEntry>();
    private readonly object logLock = new object();
    private const int MaxLogCount = 100;

    private Vector2 logScrollPosition = Vector2.zero;
    private bool autoScroll = true;
    private bool isExpanded = true;
    private bool scrollToBottom = false;

    public Rect Rect { get; private set; }
    public bool IsExpanded => isExpanded;
    public bool AutoScroll => autoScroll;

    // Cached GUI styles
    private GUIStyle headerTitleStyle;
    private GUIStyle headerButtonStyle;
    private GUIStyle logInfoStyle;
    private GUIStyle logWarnStyle;
    private GUIStyle logErrorStyle;
    private GUIStyle logPlaceholderStyle;
    private GUIStyle panelBoxStyle;
    private int lastScreenHeight = 0;

    public void OnEnable()
    {
        Application.logMessageReceived += HandleLog;
    }

    public void OnDisable()
    {
        Application.logMessageReceived -= HandleLog;
    }

    private void HandleLog(string logString, string stackTrace, LogType type)
    {
        lock (logLock)
        {
            logs.Add(new LogEntry
            {
                message = logString,
                type = type,
                timestamp = DateTime.Now.ToString("HH:mm:ss")
            });

            if (logs.Count > MaxLogCount)
            {
                logs.RemoveAt(0);
            }

            if (autoScroll)
            {
                scrollToBottom = true;
            }
        }
    }

    public void Clear()
    {
        lock (logLock)
        {
            logs.Clear();
        }
    }

    public void Scroll(float delta)
    {
        logScrollPosition.y = Mathf.Max(0, logScrollPosition.y + delta);
        autoScroll = false;
    }

    public bool Contains(Vector2 guiPos)
    {
        return Rect.Contains(guiPos);
    }

    private void EnsureStyles()
    {
        if (headerTitleStyle != null && lastScreenHeight == Screen.height)
            return;

        lastScreenHeight = Screen.height;

        int baseFontSize = Mathf.Clamp(Screen.height / 55, 14, 22);

        headerTitleStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = Mathf.Clamp(baseFontSize + 2, 16, 24),
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft
        };
        headerTitleStyle.normal.textColor = Color.white;

        headerButtonStyle = new GUIStyle(GUI.skin.button)
        {
            fontSize = Mathf.Clamp(baseFontSize - 2, 12, 18),
            fixedHeight = 0
        };

        logInfoStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = baseFontSize,
            wordWrap = true
        };
        logInfoStyle.normal.textColor = new Color(0.9f, 0.95f, 1f);

        logWarnStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = baseFontSize,
            wordWrap = true
        };
        logWarnStyle.normal.textColor = new Color(1f, 0.85f, 0.3f);

        logErrorStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = baseFontSize,
            wordWrap = true
        };
        logErrorStyle.normal.textColor = new Color(1f, 0.4f, 0.4f);

        logPlaceholderStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = baseFontSize,
            fontStyle = FontStyle.Italic,
            wordWrap = true
        };
        logPlaceholderStyle.normal.textColor = new Color(0.6f, 0.6f, 0.6f);

        panelBoxStyle = new GUIStyle(GUI.skin.box);
    }

    private GUIStyle GetStyleForType(LogType type)
    {
        switch (type)
        {
            case LogType.Error:
            case LogType.Assert:
            case LogType.Exception:
                return logErrorStyle;
            case LogType.Warning:
                return logWarnStyle;
            default:
                return logInfoStyle;
        }
    }

    private string GetLogTypePrefix(LogType type)
    {
        switch (type)
        {
            case LogType.Error:
            case LogType.Assert:
            case LogType.Exception:
                return "[ERR]";
            case LogType.Warning:
                return "[WARN]";
            default:
                return "[LOG]";
        }
    }

    /// <summary>
    /// Draws the log panel and updates its screen Rect. Returns total drawn height.
    /// </summary>
    public float Draw(Rect areaRect)
    {
        EnsureStyles();

        GUILayout.BeginVertical(panelBoxStyle);

        // Header Row
        GUILayout.BeginHorizontal();

        int count;
        lock (logLock)
        {
            count = logs.Count;
        }

        string title = "Logs" + (count > 0 ? $" ({count})" : "");
        GUILayout.Label(title, headerTitleStyle);

        GUILayout.FlexibleSpace();

        float btnHeight = Mathf.Clamp(Screen.height / 28f, 32f, 48f);

        string autoScrollText = autoScroll ? "Auto Scroll: ON" : "Auto Scroll: OFF";
        if (GUILayout.Button(autoScrollText, headerButtonStyle, GUILayout.Height(btnHeight)))
        {
            autoScroll = !autoScroll;
            if (autoScroll)
            {
                scrollToBottom = true;
            }
        }

        if (GUILayout.Button("Clear", headerButtonStyle, GUILayout.Height(btnHeight)))
        {
            Clear();
        }

        string toggleText = isExpanded ? "Collapse" : "Expand";
        if (GUILayout.Button(toggleText, headerButtonStyle, GUILayout.Height(btnHeight)))
        {
            isExpanded = !isExpanded;
        }

        GUILayout.EndHorizontal();

        float panelTotalHeight = btnHeight + 14f;

        // Scrollable Log Output (when expanded)
        if (isExpanded)
        {
            GUILayout.Space(4f);

            float logScrollHeight = Mathf.Clamp(areaRect.height * 0.28f, 110f, 320f);
            logScrollPosition = GUILayout.BeginScrollView(
                logScrollPosition,
                false,
                false,
                GUIStyle.none,
                GUI.skin.verticalScrollbar,
                GUILayout.Height(logScrollHeight)
            );

            lock (logLock)
            {
                if (logs.Count == 0)
                {
                    GUILayout.Label("No logs yet. Tap buttons below to run billing actions.", logPlaceholderStyle);
                }
                else
                {
                    for (int i = 0; i < logs.Count; i++)
                    {
                        var entry = logs[i];
                        string line = $"[{entry.timestamp}] {GetLogTypePrefix(entry.type)} {entry.message}";
                        GUILayout.Label(line, GetStyleForType(entry.type));
                    }
                }
            }

            if (autoScroll && scrollToBottom && Event.current.type == EventType.Repaint)
            {
                logScrollPosition.y = float.MaxValue;
                scrollToBottom = false;
            }

            GUILayout.EndScrollView();

            panelTotalHeight += logScrollHeight + 8f;
        }

        GUILayout.EndVertical();

        // Update Rect for hit testing
        Rect = new Rect(areaRect.x, areaRect.y, areaRect.width, panelTotalHeight);

        return panelTotalHeight;
    }
}

#endif
