using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

// The picker never activates a Windows text box. Keep its selection and modifier
// state separate from the keys sent to the foreground application.
sealed class EmojiSearchEditor
{
    readonly HashSet<KeyDef> held = new(), locked = new();
    int anchor;
    public int Caret { get; private set; }
    public int Start => Math.Min(anchor, Caret);
    public int End => Math.Max(anchor, Caret);
    public string Text { get; private set; } = "";
    public bool CapsInverted { get; private set; }
    public bool IsHeld(KeyDef key) => held.Contains(key);
    public bool IsHeld(string label) => held.Any(k => k.Label == label);
    public bool IsLocked(KeyDef key) => locked.Contains(key);

    public void Leave()
    {
        held.Clear();
        locked.Clear();
        CapsInverted = false;
        anchor = Caret;
    }

    public void Clear()
    {
        Text = "";
        anchor = Caret = 0;
    }

    int Adjacent(int direction, bool word)
    {
        int pos = Caret;
        if (direction < 0)
        {
            if (word) while (pos > 0 && char.IsWhiteSpace(Text[pos - 1])) pos--;
            if (pos == 0) return 0;
            var stops = StringInfo.ParseCombiningCharacters(Text);
            int i = Array.BinarySearch(stops, pos);
            i = i < 0 ? ~i - 1 : i - 1;
            if (word) while (i > 0 && !char.IsWhiteSpace(Text[stops[i - 1]])) i--;
            return stops[i];
        }
        if (pos == Text.Length) return pos;
        if (!word) return pos + StringInfo.GetNextTextElementLength(Text, pos);
        while (pos < Text.Length && !char.IsWhiteSpace(Text[pos])) pos += StringInfo.GetNextTextElementLength(Text, pos);
        while (pos < Text.Length && char.IsWhiteSpace(Text[pos])) pos++;
        return pos;
    }

    public void Press(KeyDef key, string value)
    {
        if (key.Mod)
        {
            if (key.Label is "Sft" or "Ctl" or "AltGr")
            {
                if (!held.Add(key) && !locked.Add(key)) { held.Remove(key); locked.Remove(key); }
            }
            return;
        }
        if (key.Label == "Cap") { CapsInverted = !CapsInverted; return; }
        bool shift = IsHeld("Sft"), ctrl = IsHeld("Ctl");
        held.IntersectWith(locked);
        if (ctrl && key.Label == "a") { anchor = 0; Caret = Text.Length; return; }
        if (key.Label is "Hme" or "End" or "←" or "→" or "↑" or "↓")
        {
            Caret = key.Label switch
            {
                "Hme" or "↑" => 0,
                "End" or "↓" => Text.Length,
                "←" => !shift && Start != End ? Start : Adjacent(-1, ctrl),
                _ => !shift && Start != End ? End : Adjacent(1, ctrl)
            };
            if (!shift) anchor = Caret;
            return;
        }
        if (key.Label is "BkSp" or "Del")
        {
            if (anchor == Caret) anchor = Adjacent(key.Label == "BkSp" ? -1 : 1, ctrl);
            value = "";
        }
        else
        {
            if (ctrl) return;
            if (key.Label == "Space") value = " ";
            if (string.IsNullOrEmpty(value) || value.Any(char.IsControl)) return;
        }
        int next = Start + value.Length;
        if (next + Text.Length - End > 64) return;
        Text = Text[..Start] + value + Text[End..];
        anchor = Caret = next;
    }
}
