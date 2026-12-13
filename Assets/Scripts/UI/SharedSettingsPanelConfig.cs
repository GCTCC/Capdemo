using UnityEngine;

// Resources에 원본 프리팹 참조만 둔다. 허브와 곡 선택에서 같은 설정 프리팹을 사용한다.
public class SharedSettingsPanelConfig : ScriptableObject
{
    public const string ResourcePath = "UI/SharedSettingsPanel";
    public SettingsPanel prefab;

    public static SettingsPanel Spawn()
    {
        var config = Resources.Load<SharedSettingsPanelConfig>(ResourcePath);
        if (config == null || config.prefab == null)
        {
            Debug.LogError("[설정] Resources/UI/SharedSettingsPanel의 Prefab에 허브의 SettingsPanel을 연결하세요.");
            return null;
        }
        return HoloPopup.Spawn(config.prefab);
    }
}
