using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// 리듬게임 6레인 전용. 스토리/메뉴의 InputActionAsset은 수정하지 않는다.
public static class RhythmKeyBindings
{
    public const int LaneCount = 6;
    public const string SaveKey = "RhythmGame.LaneKeys.v1";
    private static readonly Key[] Defaults = { Key.A, Key.S, Key.D, Key.J, Key.K, Key.L };
    private static Key[] keys;
    public static event Action Changed;

    [Serializable] private class SavedKeys { public int version = 1; public string[] names; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRuntime() { keys = null; Changed = null; }

    public static Key GetKey(int lane)
    {
        Load();
        if (lane < 0 || lane >= LaneCount) throw new ArgumentOutOfRangeException(nameof(lane));
        return keys[lane];
    }

    public static bool IsAssignable(Key key)
    {
        if (!Enum.IsDefined(typeof(Key), key)) return false;
        string name = key.ToString();
        if (name.Length == 1 && name[0] >= 'A' && name[0] <= 'Z') return true;
        if (name.StartsWith("Digit", StringComparison.Ordinal) && name.Length == 6
            && name[5] >= '0' && name[5] <= '9') return true;
        if (name.StartsWith("Numpad", StringComparison.Ordinal) && name.Length == 7
            && name[6] >= '0' && name[6] <= '9') return true;
        switch (key)
        {
            case Key.Backquote: case Key.Minus: case Key.Equals:
            case Key.LeftBracket: case Key.RightBracket: case Key.Backslash:
            case Key.Semicolon: case Key.Quote: case Key.Comma: case Key.Period: case Key.Slash:
            case Key.NumpadDivide: case Key.NumpadMultiply: case Key.NumpadMinus:
            case Key.NumpadPlus: case Key.NumpadPeriod: return true;
            default: return false; // ESC, F키, 공백/엔터/탭/방향키, 수정키/잠금키 등은 예약한다.
        }
    }

    public static bool TrySet(int lane, Key key, out int swappedLane)
    {
        Load(); swappedLane = -1;
        if (lane < 0 || lane >= LaneCount || !IsAssignable(key)) return false;
        if (keys[lane] == key) return true;
        for (int i = 0; i < LaneCount; i++)
            if (i != lane && keys[i] == key) { swappedLane = i; break; }
        Key previous = keys[lane];
        keys[lane] = key;
        if (swappedLane >= 0) keys[swappedLane] = previous;
        var data = new SavedKeys { names = new string[LaneCount] };
        for (int i = 0; i < LaneCount; i++) data.names[i] = keys[i].ToString();
        PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(data));
        PlayerPrefs.Save();
        Changed?.Invoke();
        return true;
    }

    private static void Load()
    {
        if (keys != null) return;
        keys = (Key[])Defaults.Clone();
        string json = PlayerPrefs.GetString(SaveKey, "");
        if (string.IsNullOrEmpty(json)) return;
        try
        {
            var data = JsonUtility.FromJson<SavedKeys>(json);
            if (data == null || data.version != 1 || data.names == null || data.names.Length != LaneCount) return;
            var loaded = new Key[LaneCount];
            var seen = new HashSet<Key>();
            for (int i = 0; i < LaneCount; i++)
                if (!Enum.TryParse(data.names[i], out loaded[i]) || !IsAssignable(loaded[i]) || !seen.Add(loaded[i])) return;
            keys = loaded;
        }
        catch (ArgumentException) { /* 잘못된 저장 데이터는 기본 키로 복구한다. */ }
    }

    public static string GetPath(int lane)
    {
        string name = GetKey(lane).ToString();
        if (name.StartsWith("Digit", StringComparison.Ordinal)) name = name.Substring(5);
        return "<Keyboard>/" + name.ToLowerInvariant();
    }

    public static string GetLabel(int lane)
    {
        string name = GetKey(lane).ToString();
        if (name.StartsWith("Digit", StringComparison.Ordinal)) return name.Substring(5);
        if (name.StartsWith("Numpad", StringComparison.Ordinal)) return "NUM " + name.Substring(6).ToUpperInvariant();
        switch (GetKey(lane))
        {
            case Key.Backquote: return "`"; case Key.Minus: return "-"; case Key.Equals: return "=";
            case Key.LeftBracket: return "["; case Key.RightBracket: return "]"; case Key.Backslash: return "\\";
            case Key.Semicolon: return ";"; case Key.Quote: return "'"; case Key.Comma: return ",";
            case Key.Period: return "."; case Key.Slash: return "/";
            default: return name.ToUpperInvariant();
        }
    }

    public static string KeysHint
    {
        get { var labels = new string[LaneCount]; for (int i = 0; i < LaneCount; i++) labels[i] = GetLabel(i); return string.Join(" / ", labels); }
    }

    public static bool WasLaneKeyPressed(Keyboard keyboard)
    {
        if (keyboard == null) return false;
        for (int i = 0; i < LaneCount; i++) if (keyboard[GetKey(i)].wasPressedThisFrame) return true;
        return false;
    }

    public static InputActionMap CreateGameplayMap(InputActionAsset source, out InputAction[] lanes)
    {
        var map = source != null ? source.FindActionMap("Gameplay", true).Clone() : new InputActionMap("Gameplay");
        lanes = new InputAction[LaneCount];
        for (int i = 0; i < LaneCount; i++)
            lanes[i] = source != null ? map.FindAction("Lane" + (i + 1), true)
                : map.AddAction("Lane" + (i + 1), InputActionType.Button);
        ApplyToMap(map, lanes);
        return map;
    }

    public static void ApplyToMap(InputActionMap map, InputAction[] lanes)
    {
        if (map == null || lanes == null) return;
        bool enabled = map.enabled;
        map.Disable();
        try
        {
            for (int lane = 0; lane < Math.Min(LaneCount, lanes.Length); lane++)
            {
                var action = lanes[lane]; if (action == null) continue;
                int primary = -1;
                for (int i = 0; i < action.bindings.Count; i++)
                {
                    var binding = action.bindings[i];
                    if (binding.path == null || !binding.path.StartsWith("<Keyboard>/", StringComparison.OrdinalIgnoreCase)) continue;
                    if (!binding.isComposite && !binding.isPartOfComposite && primary < 0) primary = i;
                    action.ApplyBindingOverride(i, string.Empty);
                }
                if (primary >= 0) action.ApplyBindingOverride(primary, GetPath(lane));
                else action.AddBinding(GetPath(lane));
            }
        }
        finally { if (enabled) map.Enable(); }
    }
}
