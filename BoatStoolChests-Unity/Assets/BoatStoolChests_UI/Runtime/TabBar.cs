// TabBar.cs - a row of tabs in the shared KydlCore UI look.

using System;
using System.Collections.Generic;
using KydlCore.Ui;
using UnityEngine;
using UnityEngine.UIElements;

namespace BoatStoolChests.Ui;

/// <summary>
///     A row of tabs in the shared KydlCore.Ui look (flat buttons, the chosen one gold with a gold underline). Shared
///     through the mod template (Claude\template, from WhipItUp, user 2026-10-27). Root goes into the window; `changed`
///     gets the index of the tab that was picked.
/// </summary>
internal sealed class TabBar
{
    // the window body's own side padding, so the bar lines up with the content below it
    private const float RailMargin = 18f;

    // px at the 1080p reference of the shared panel: gap above the rail, between tabs, tab padding, underline.
    private const float RailTop = 8f;
    private const float TabGap = 4f;
    private const float TabPadVertical = 8f;
    private const float TabPadHorizontal = 22f;
    private const float UnderlineWidth = 3f;

    private readonly List<Button> _buttons = new();
    private readonly Action<int> _changed;

    /// Builds the bar with `names` and selects `selected` (the first call does not fire `changed`).
    internal TabBar(IList<string> names, int selected, Action<int> changed)
    {
        _changed = changed;
        Root = new VisualElement { name = "kydl-tabs" };
        Root.style.flexDirection = FlexDirection.Row;
        Root.style.flexShrink = 0;
        Root.style.marginLeft = RailMargin;
        Root.style.marginRight = RailMargin;
        Root.style.marginTop = RailTop;
        Root.style.borderBottomWidth = 1;
        Root.style.borderBottomColor = UiKit.Border;
        for (int i = 0; i < names.Count; i++)
        {
            int index = i;
            var b = new Button(() => Select(index)) { text = names[i] };
            b.style.flexShrink = 0;
            b.style.marginLeft = 0;
            b.style.marginRight = TabGap;
            b.style.marginTop = 0;
            b.style.marginBottom = 0;
            UiKit.Pad(b, TabPadVertical, TabPadHorizontal);
            b.style.borderTopWidth = 0;
            b.style.borderLeftWidth = 0;
            b.style.borderRightWidth = 0;
            b.style.borderBottomWidth = UnderlineWidth;
            UiKit.Radius(b, 0);
            UiKit.Fade(b, "background-color", "color");
            b.RegisterCallback<PointerEnterEvent>(e => Paint(index, true));
            b.RegisterCallback<PointerLeaveEvent>(e => Paint(index, false));
            _buttons.Add(b);
            Root.Add(b);
        }

        Show(Mathf.Clamp(selected, 0, Math.Max(0, names.Count - 1)));
        UiLog.Verbose("TabBar: built with " + names.Count + " tab(s) [" + string.Join(", ", names) + "], selected " +
                      Selected);
    }

    internal VisualElement Root { get; }
    internal int Selected { get; private set; } = -1;

    /// Picks a tab. The same tab again does nothing. Expected outcome: returns whether `index` is the selected tab
    /// afterwards.
    internal bool Select(int index)
    {
        if (index < 0 || index >= _buttons.Count)
        {
            UiLog.Verbose("TabBar: tab " + index + " does not exist (" + _buttons.Count + " tabs), selection stays " +
                          Selected);
            return Selected == index;
        }

        if (index == Selected)
        {
            return Selected == index;
        }

        UiLog.Verbose("TabBar: tab " + Selected + " -> " + index + " ('" + _buttons[index].text + "')");
        Show(index);
        if (_changed != null)
        {
            _changed(index);
        }

        return Selected == index;
    }

    private void Show(int index)
    {
        Selected = index;
        for (int i = 0; i < _buttons.Count; i++)
        {
            Paint(i, false);
        }
    }

    /// <summary>
    ///     The selected tab is light, a tab under the mouse is the hover colour, every other tab is clear.
    /// </summary>
    private static Color TabBackground(bool active, bool hover)
    {
        if (active)
        {
            return UiKit.PanelLight;
        }

        return hover ? UiKit.PanelHover : Color.clear;
    }

    private void Paint(int index, bool hover)
    {
        Button b = _buttons[index];
        bool active = index == Selected;
        b.style.backgroundColor = TabBackground(active, hover);
        UiKit.TabText(b, active, hover);
        b.style.borderBottomColor = active ? UiKit.Gold : Color.clear;
    }
}
