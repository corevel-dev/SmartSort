using System;
using EFT.InventoryLogic;
using EFT.UI.DragAndDrop;
using Il2CppInterop.Runtime.Injection;
using SmartSort.Sorting;
using SmartSort.Utils;
using UnityEngine;

namespace SmartSort.UI;

/// <summary>
/// Injected IL2CPP MonoBehaviour that draws the Smart Sort settings menu with IMGUI.
/// The menu opens from the stock Sort button (F9 also opens it for the last shown stash/container panel).
/// </summary>
public class SortMenuBehaviour : MonoBehaviour
{
    private const float MenuWidth = 580f;
    private const float MenuHeight = 538f;
    private const float Pad = 18f;
    private const float RowGap = 6f;
    private const float ToggleHeight = 38f;
    private const float DirButtonHeight = 42f;

    private static SortMenuBehaviour _instance;
    private static GridSortPanel _lastPanel;
    private static bool _open;
    private static InventoryController _controller;
    private static CompoundItem _item;
    private static SortOptions _options;

    private static Font _font;
    private static GUIStyle _titleStyle;
    private static GUIStyle _subtitleStyle;
    private static GUIStyle _sectionStyle;
    private static GUIStyle _dirButtonStyle;
    private static GUIStyle _buttonStyle;
    private static GUIStyle _statusOnStyle;
    private static GUIStyle _statusOffStyle;
    private static GUIStyle _primaryStyle;
    private static GUIStyle _hintStyle;
    private static GUIStyle _busyStyle;

    public SortMenuBehaviour(IntPtr pointer) : base(pointer) { }

    public static void EnsureInstance()
    {
        if (_instance != null)
        {
            return;
        }
        try
        {
            ClassInjector.RegisterTypeInIl2Cpp<SortMenuBehaviour>();
            var go = new GameObject("SmartSortMenu");
            UnityEngine.Object.DontDestroyOnLoad(go);
            _instance = go.AddComponent<SortMenuBehaviour>();
            L.Info("[SmartSort] Menu UI created");
        }
        catch (Exception ex)
        {
            L.Error("[SmartSort] Failed to create menu UI: " + ex);
        }
    }

    public static void Open(InventoryController controller, CompoundItem item)
    {
        if (controller == null || item == null)
        {
            return;
        }
        EnsureInstance();
        if (_instance == null)
        {
            L.Warning("[SmartSort] UI unavailable, sorting with current settings");
            SmartSorter.RunAsync(controller, item, SmartSortSettings.Snapshot());
            return;
        }
        _controller = controller;
        _item = item;
        _options = SmartSortSettings.Snapshot();
        _open = true;
    }

    public static void Close()
    {
        _open = false;
    }

    public static void RememberPanel(GridSortPanel panel)
    {
        _lastPanel = panel;
    }

    private static void FillRect(Rect r, Color color)
    {
        var old = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = old;
    }

    private static void EnsureStyles()
    {
        if (_buttonStyle != null)
        {
            return;
        }
        try
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }
        catch
        {
            _font = null;
        }


        _titleStyle = new GUIStyle { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, wordWrap = false, font = _font };
        _titleStyle.normal.textColor = Color.white;

        _subtitleStyle = new GUIStyle { fontSize = 13, alignment = TextAnchor.MiddleLeft, wordWrap = false, font = _font };
        _subtitleStyle.normal.textColor = new Color(0.66f, 0.71f, 0.78f, 1f);

        _sectionStyle = new GUIStyle { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, wordWrap = false, font = _font };
        _sectionStyle.normal.textColor = new Color(0.55f, 0.72f, 0.98f, 1f);

        _dirButtonStyle = new GUIStyle(GUI.skin.button)
        {
            fontSize = 15,
            alignment = TextAnchor.MiddleCenter,
            wordWrap = false,
            font = _font,
            fixedHeight = DirButtonHeight,
            padding = new RectOffset(8, 8, 4, 4),
        };

        _buttonStyle = new GUIStyle(GUI.skin.button)
        {
            fontSize = 15,
            alignment = TextAnchor.MiddleLeft,
            wordWrap = false,
            font = _font,
            fixedHeight = ToggleHeight,
            padding = new RectOffset(14, 14, 4, 4),
        };

        _statusOnStyle = new GUIStyle { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight, wordWrap = false, font = _font };
        _statusOnStyle.normal.textColor = new Color(0.92f, 1f, 0.93f, 1f);

        _statusOffStyle = new GUIStyle { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight, wordWrap = false, font = _font };
        _statusOffStyle.normal.textColor = new Color(0.68f, 0.72f, 0.78f, 1f);

        _primaryStyle = new GUIStyle(GUI.skin.button)
        {
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            wordWrap = false,
            font = _font,
            fixedHeight = 44,
        };

        _hintStyle = new GUIStyle { fontSize = 12, alignment = TextAnchor.UpperLeft, wordWrap = true, font = _font };
        _hintStyle.normal.textColor = new Color(0.62f, 0.67f, 0.74f, 1f);

        _busyStyle = new GUIStyle(GUI.skin.box)
        {
            fontSize = 15,
            alignment = TextAnchor.MiddleCenter,
            font = _font,
        };
        _busyStyle.normal.textColor = Color.white;
    }

    private void Update()
    {
        try
        {
            if (_open)
            {
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    Close();
                    return;
                }
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                {
                    RunAndClose();
                    return;
                }
                if (Input.GetKeyDown(KeyCode.Alpha1) && _options != null)
                {
                    _options.Direction = SortDirection.TopToBottom;
                    SmartSortSettings.Save(_options);
                }
                else if (Input.GetKeyDown(KeyCode.Alpha2) && _options != null)
                {
                    _options.Direction = SortDirection.BottomToTop;
                    SmartSortSettings.Save(_options);
                }
                return;
            }

            if (Input.GetKeyDown(KeyCode.F9) && !SmartSorter.IsBusy && _lastPanel != null)
            {
                var controller = _lastPanel._controller;
                var item = _lastPanel._item;
                if (controller != null && item != null)
                {
                    Open(controller, item);
                }
            }
        }
        catch (Exception ex)
        {
            // Panel may already be destroyed; ignore and wait for the next Show.
            L.Debug("[SmartSort] Update: " + ex.Message);
            _lastPanel = null;
        }
    }

    private static void RunAndClose()
    {
        if (!_open || _controller == null || _item == null || _options == null)
        {
            return;
        }
        var controller = _controller;
        var item = _item;
        var options = _options.Clone();
        SmartSortSettings.Save(options);
        Close();
        SmartSorter.RunAsync(controller, item, options);
    }

    private static bool ToggleButton(Rect rect, string title, bool value)
    {
        var old = GUI.backgroundColor;
        GUI.backgroundColor = value ? new Color(0.16f, 0.52f, 0.37f, 1f) : new Color(0.27f, 0.30f, 0.35f, 1f);
        var clicked = GUI.Button(rect, title, _buttonStyle);
        GUI.backgroundColor = old;

        GUI.Label(new Rect(rect.x, rect.y, rect.width - 14f, rect.height), value ? Loc.On : Loc.Off, value ? _statusOnStyle : _statusOffStyle);
        return clicked;
    }

    private void OnGUI()
    {
        try
        {
            EnsureStyles();

            if (SmartSorter.IsBusy)
            {
                var busyRect = new Rect((Screen.width - 280f) / 2f, 28f, 280f, 36f);
                var old = GUI.backgroundColor;
                GUI.backgroundColor = new Color(0.18f, 0.38f, 0.78f, 0.95f);
                GUI.Box(busyRect, string.IsNullOrEmpty(SmartSorter.Status) ? Loc.Busy : SmartSorter.Status, _busyStyle);
                GUI.backgroundColor = old;
            }

            if (!_open || _controller == null || _item == null || _options == null)
            {
                return;
            }

            var ev = Event.current;
            if (ev == null)
            {
                return;
            }

            if (ev.type == EventType.KeyDown && ev.keyCode == KeyCode.Escape)
            {
                Close();
                ev.Use();
                return;
            }

            var rect = new Rect((Screen.width - MenuWidth) / 2f, (Screen.height - MenuHeight) / 2f, MenuWidth, MenuHeight);
            FillRect(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.55f));
            // subtle shadow + dark panel + accent bar
            FillRect(new Rect(rect.x + 6f, rect.y + 8f, rect.width, rect.height), new Color(0f, 0f, 0f, 0.35f));
            FillRect(rect, new Color(0.075f, 0.095f, 0.13f, 0.985f));
            FillRect(new Rect(rect.x, rect.y, rect.width, 3f), new Color(0.27f, 0.55f, 0.98f, 1f));

            var x = rect.x + Pad;
            var contentW = rect.width - Pad * 2f;
            var y = rect.y + 16f;

            GUI.Label(new Rect(x, y, contentW, 30f), Loc.Title, _titleStyle);
            y += 30f;
            GUI.Label(new Rect(x, y, contentW, 18f), Loc.Subtitle, _subtitleStyle);
            y += 18f + 12f;

            // --- direction -------------------------------------------------
            GUI.Label(new Rect(x, y, contentW, 16f), Loc.SectionDirection, _sectionStyle);
            y += 16f + 4f;
            var dirW = (contentW - 10f) / 2f;
            var leftRect = new Rect(x, y, dirW, DirButtonHeight);
            var rightRect = new Rect(x + dirW + 10f, y, dirW, DirButtonHeight);
            var oldBg = GUI.backgroundColor;
            GUI.backgroundColor = _options.Direction == SortDirection.TopToBottom ? new Color(0.24f, 0.50f, 0.96f, 1f) : new Color(0.27f, 0.30f, 0.35f, 1f);
            if (GUI.Button(leftRect, _options.Direction == SortDirection.TopToBottom ? "> " + Loc.DirTop : Loc.DirTop, _dirButtonStyle))
            {
                _options.Direction = SortDirection.TopToBottom;
                SmartSortSettings.Save(_options);
            }
            GUI.backgroundColor = _options.Direction == SortDirection.BottomToTop ? new Color(0.24f, 0.50f, 0.96f, 1f) : new Color(0.27f, 0.30f, 0.35f, 1f);
            if (GUI.Button(rightRect, _options.Direction == SortDirection.BottomToTop ? "> " + Loc.DirBottom : Loc.DirBottom, _dirButtonStyle))
            {
                _options.Direction = SortDirection.BottomToTop;
                SmartSortSettings.Save(_options);
            }
            GUI.backgroundColor = oldBg;
            y += DirButtonHeight + 4f;
            GUI.Label(
                new Rect(x, y, contentW, 16f),
                _options.Direction == SortDirection.TopToBottom ? Loc.DirTopHint : Loc.DirBottomHint,
                _hintStyle
            );
            y += 16f + 10f;

            // --- containers -------------------------------------------------
            GUI.Label(new Rect(x, y, contentW, 16f), Loc.SectionContainers, _sectionStyle);
            y += 16f + 4f;

            if (ToggleButton(new Rect(x, y, contentW, ToggleHeight), Loc.Cases, _options.FillCases))
            {
                _options.FillCases = !_options.FillCases;
                SmartSortSettings.Save(_options);
            }
            y += ToggleHeight + RowGap;
            if (ToggleButton(new Rect(x, y, contentW, ToggleHeight), Loc.Backpacks, _options.FillBackpacks))
            {
                _options.FillBackpacks = !_options.FillBackpacks;
                SmartSortSettings.Save(_options);
            }
            y += ToggleHeight + RowGap;
            if (ToggleButton(new Rect(x, y, contentW, ToggleHeight), Loc.Rigs, _options.FillRigs))
            {
                _options.FillRigs = !_options.FillRigs;
                SmartSortSettings.Save(_options);
            }
            y += ToggleHeight + 8f;

            if (ToggleButton(new Rect(x, y, contentW, ToggleHeight), Loc.CompactContainers, _options.CompactContainers))
            {
                _options.CompactContainers = !_options.CompactContainers;
                SmartSortSettings.Save(_options);
            }
            y += ToggleHeight + 8f;

            // language switch row
            GUI.backgroundColor = new Color(0.22f, 0.34f, 0.55f, 1f);
            if (GUI.Button(new Rect(x, y, contentW, ToggleHeight), Loc.LanguageToggle, _buttonStyle))
            {
                SmartSortSettings.ToggleLanguage();
            }
            GUI.backgroundColor = oldBg;
            y += ToggleHeight + 8f;

            GUI.Label(new Rect(x, y, contentW, 48f), Loc.Hint, _hintStyle);
            y += 48f + 12f;

            // --- footer -----------------------------------------------------
            var sortW = (contentW - 10f) * 0.62f;
            var cancelW = contentW - 10f - sortW;
            GUI.backgroundColor = new Color(0.18f, 0.48f, 0.90f, 1f);
            if (GUI.Button(new Rect(x, y, sortW, 44f), Loc.SortButton, _primaryStyle))
            {
                RunAndClose();
                ev.Use();
                return;
            }
            GUI.backgroundColor = new Color(0.27f, 0.30f, 0.35f, 1f);
            if (GUI.Button(new Rect(x + sortW + 10f, y, cancelW, 44f), Loc.CancelButton, _primaryStyle))
            {
                Close();
                ev.Use();
                return;
            }
            GUI.backgroundColor = oldBg;

            if (rect.Contains(ev.mousePosition) &&
                (ev.type == EventType.MouseDown || ev.type == EventType.MouseUp || ev.type == EventType.ScrollWheel))
            {
                ev.Use();
            }
        }
        catch (Exception ex)
        {
            L.Error("[SmartSort] OnGUI error: " + ex);
        }
    }
}
