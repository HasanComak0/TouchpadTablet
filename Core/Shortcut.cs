namespace TouchpadTablet.Core;

/// <summary>Bir kısayol: bir tuş ve isteğe bağlı Ctrl/Alt/Shift.</summary>
public readonly record struct Shortcut(Keys Key, bool Ctrl = false, bool Alt = false, bool Shift = false)
{
    /// <summary>RegisterHotKey için değiştirici bayrakları (Alt=1, Ctrl=2, Shift=4).</summary>
    public uint Modifiers => (Alt ? 1u : 0u) | (Ctrl ? 2u : 0u) | (Shift ? 4u : 0u);

    public bool HasModifier => Ctrl || Alt || Shift;
    public bool IsFunctionKey => Key >= Keys.F1 && Key <= Keys.F24;

    public override string ToString()
    {
        var parts = new List<string>();
        if (Ctrl) parts.Add("Ctrl");
        if (Alt) parts.Add("Alt");
        if (Shift) parts.Add("Shift");
        parts.Add(KeyName(Key));
        return string.Join("+", parts);
    }

    static string KeyName(Keys k) =>
        k >= Keys.D0 && k <= Keys.D9 ? ((int)k - (int)Keys.D0).ToString() : k.ToString();

    public static bool TryParse(string? text, out Shortcut shortcut)
    {
        shortcut = default;
        if (string.IsNullOrWhiteSpace(text)) return false;

        bool ctrl = false, alt = false, shift = false;
        Keys? key = null;

        foreach (var raw in text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            switch (raw.ToLowerInvariant())
            {
                case "ctrl": ctrl = true; break;
                case "alt": alt = true; break;
                case "shift": shift = true; break;
                default:
                    if (raw.Length == 1 && char.IsDigit(raw[0]))
                        key = Keys.D0 + (raw[0] - '0');
                    else if (Enum.TryParse<Keys>(raw, true, out var parsed) && parsed != Keys.None)
                        key = parsed;
                    else
                        return false;
                    break;
            }
        }

        if (key is null) return false;
        shortcut = new Shortcut(key.Value, ctrl, alt, shift);
        return true;
    }
}
