#if UNITY_EDITOR
using RotationAlert;
using UdonSharpEditor;
using UnityEditor;
using UnityEngine;

namespace RotationAlertEditor
{
    internal abstract class RotationAlertInspector : Editor
    {
        private const string LanguageKey = "TenteEEEE.RotationAlert.InspectorJapanese";
        private static readonly string[] Languages = { "日本語", "English" };
        private bool japanese;

        public sealed override void OnInspectorGUI()
        {
            if (UdonSharpGUI.DrawDefaultUdonSharpBehaviourHeader(targets, drawScript: false)) return;

            japanese = EditorPrefs.GetBool(LanguageKey, Application.systemLanguage == SystemLanguage.Japanese);
            int language = EditorGUILayout.Popup(Text("Inspector 言語", "Inspector language"), japanese ? 0 : 1, Languages);
            if (japanese != (language == 0))
            {
                japanese = language == 0;
                EditorPrefs.SetBool(LanguageKey, japanese);
            }

            serializedObject.Update();
            DrawSettings();
            serializedObject.ApplyModifiedProperties();
        }

        protected abstract void DrawSettings();

        protected string Text(string ja, string en) => japanese ? ja : en;

        protected GUIContent Label(string ja, string en, string jaHint = "", string enHint = "")
            => new GUIContent(Text(ja, en), Text(jaHint, enHint));

        protected void Heading(string ja, string en)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField(Text(ja, en), EditorStyles.boldLabel);
        }

        protected bool Foldout(string section, string ja, string en)
        {
            string key = $"TenteEEEE.RotationAlert.{GetType().Name}.{section}";
            bool wasOpen = SessionState.GetBool(key, false);
            bool open = EditorGUILayout.Foldout(wasOpen, Text(ja, en), true);
            if (open != wasOpen) SessionState.SetBool(key, open);
            return open;
        }

        protected void Hint(string ja, string en)
            => EditorGUILayout.HelpBox(Text(ja, en), MessageType.None);

        protected SerializedProperty Find(string name) => serializedObject.FindProperty(name);

        protected void Field(string name, string ja, string en, string jaHint = "", string enHint = "")
            => EditorGUILayout.PropertyField(Find(name), Label(ja, en, jaHint, enHint), true);
    }

    [CustomEditor(typeof(RotationAlertCore))]
    [CanEditMultipleObjects]
    internal sealed class RotationAlertCoreInspector : RotationAlertInspector
    {
        protected override void DrawSettings()
        {
            Heading("スケジュールの初期値", "Schedule defaults");
            Hint("準備時間を 0 分にすると、開始操作で第1ローテーションがすぐに始まります。",
                "Set prep time to 0 minutes to begin the first rotation immediately.");
            using (new EditorGUI.DisabledScope(EditorApplication.isPlaying))
            {
                Field(nameof(RotationAlertCore.defaultInitialPreparationMinutes), "準備時間（分）", "Prep time (min)",
                    "開始操作から第1ローテーションまで。0〜30分。", "Time before the first rotation. Range: 0–30 minutes.");
                Field(nameof(RotationAlertCore.defaultRotationMinutes), "ローテ時間（分）", "Rotation (min)",
                    "1回あたりの活動時間。1〜60分。", "Activity time per rotation. Range: 1–60 minutes.");
                Field(nameof(RotationAlertCore.defaultIntervalMinutes), "休憩時間（分）", "Break (min)",
                    "ローテ間の休憩。0で休憩なし。", "Time between rotations. Set to 0 to skip breaks.");
                Field(nameof(RotationAlertCore.defaultRotationCount), "ローテ回数", "Rotation count",
                    "1〜30回。", "Range: 1–30 rotations.");
                Field(nameof(RotationAlertCore.defaultWarnMinutes), "終了予告（分前）", "Warning (min before end)",
                    "0で予告なし。最大値はローテ時間から1分引いた値です。",
                    "Set to 0 to disable warnings. The maximum is the rotation length minus one minute.");
            }
            if (EditorApplication.isPlaying)
                Hint("再生中の時間設定はワールド内の操作パネルで変更できます。",
                    "Use the in-world panel to adjust the schedule during Play mode.");

            if (!Foldout("integration", "詳細 · 外部連携", "Advanced · Integration")) return;
            using (new EditorGUI.IndentLevelScope())
            {
                Field(nameof(RotationAlertCore.listeners), "イベント送信先", "Event listeners",
                    "合図やスケジュール変更を受け取る UdonBehaviour。", "Udon behaviours that receive cue and schedule events.");
                Field(nameof(RotationAlertCore.preStartSec), "休憩の秒読み（秒前）", "Break countdown (sec)",
                    "次のローテ開始前に OnIntervalCountdown を送ります。0で無効。",
                    "Seconds before the next rotation to send OnIntervalCountdown. Set to 0 to disable.");
            }
        }
    }

    [CustomEditor(typeof(RotationAlertAudio))]
    [CanEditMultipleObjects]
    internal sealed class RotationAlertAudioInspector : RotationAlertInspector
    {
        // Matches RotationAlertAudio cue IDs. ID 3 is the silent interval event.
        private static readonly int[] AudibleCues = { 0, 1, 2, 4 };
        private static readonly string[] CueNamesJa = { "ローテ開始", "終了予告", "ローテ終了", "", "全ローテ終了" };
        private static readonly string[] CueNamesEn = { "Rotation start", "End warning", "Rotation end", "", "All rotations finished" };

        protected override void DrawSettings()
        {
            Heading("合図の音源", "Chime clips");
            DrawCues(nameof(RotationAlertAudio.cueClips), "音源リスト", "Clip list");
            Field(nameof(RotationAlertAudio.uiClick), "ボタン操作音", "Button click clip");

            if (Foldout("playback", "詳細 · 音量と繰り返し", "Advanced · Volume and repeats"))
            {
                using (new EditorGUI.IndentLevelScope())
                {
                    Heading("合図ごとの音量", "Volume by chime");
                    DrawCues(nameof(RotationAlertAudio.cueVolumes), "音量リスト", "Volume list");
                    Field(nameof(RotationAlertAudio.uiClickVolume), "ボタン音量", "Button click volume");
                    Heading("合図の再生回数（1〜3回）", "Plays per chime (1–3)");
                    DrawCues(nameof(RotationAlertAudio.cueRepeats), "再生回数リスト", "Repeat list");
                    Field(nameof(RotationAlertAudio.repeatGap), "繰り返し間隔（秒）", "Repeat gap (sec)");
                    Field(nameof(RotationAlertAudio.muted), "ミュートで開始", "Start muted");
                }
            }
            if (!Foldout("references", "詳細 · 音声の参照先", "Advanced · Audio references")) return;
            using (new EditorGUI.IndentLevelScope())
            {
                Field(nameof(RotationAlertAudio.core), "タイマー", "Timer");
                Field(nameof(RotationAlertAudio.source), "音声出力", "Audio source");
            }
        }

        private void DrawCues(string name, string ja, string en)
        {
            SerializedProperty array = Find(name);
            if (array.minArraySize != 5 || array.arraySize != 5)
            {
                // Preserve nonstandard lists created by existing scenes or scripts.
                EditorGUILayout.PropertyField(array, Label(ja, en), true);
                return;
            }
            foreach (int id in AudibleCues)
                EditorGUILayout.PropertyField(array.GetArrayElementAtIndex(id), Label(CueNamesJa[id], CueNamesEn[id]));
        }
    }

    [CustomEditor(typeof(RotationAlertDisplay))]
    [CanEditMultipleObjects]
    internal sealed class RotationAlertDisplayInspector : RotationAlertInspector
    {
        protected override void DrawSettings()
        {
            Heading("表示設定", "Display settings");
            Field(nameof(RotationAlertDisplay.core), "参照するタイマー", "Timer to display",
                "表示板では、操作パネルの RotationAlertCore を指定します。",
                "For a display board, assign the control panel's RotationAlertCore.");
            SerializedProperty core = Find(nameof(RotationAlertDisplay.core));
            if (!core.hasMultipleDifferentValues && core.objectReferenceValue == null)
                Hint("操作パネルを割り当てると、同じ残り時間を表示できます。",
                    "Assign a control panel to show its countdown.");

            SerializedProperty raycaster = Find(nameof(RotationAlertDisplay.uiRaycaster));
            if (raycaster.hasMultipleDifferentValues || raycaster.objectReferenceValue != null)
                Field(nameof(RotationAlertDisplay.interactRange), "操作できる距離（m）", "Interaction range (m)",
                    "Canvas からこの距離以内でパネルを操作できます。",
                    "Players can operate the panel within this distance of its canvas.");

            if (!Foldout("references", "詳細 · UI の参照先", "Advanced · UI references")) return;
            using (new EditorGUI.IndentLevelScope())
            {
                Field(nameof(RotationAlertDisplay.alertAudio), "操作音", "Panel audio");
                Field(nameof(RotationAlertDisplay.uiRaycaster), "入力のレイキャスター", "Graphic raycaster");
                Field(nameof(RotationAlertDisplay.phaseText), "進行状況", "Phase text");
                Field(nameof(RotationAlertDisplay.timeText), "残り時間", "Time text");
                Field(nameof(RotationAlertDisplay.subText), "補足表示", "Detail text");
                Field(nameof(RotationAlertDisplay.settingsText), "設定の要約", "Settings summary");
                Field(nameof(RotationAlertDisplay.progressFill), "進捗バー", "Progress fill");
                Field(nameof(RotationAlertDisplay.accentImages), "状態色を変える画像", "Accent images");
                Field(nameof(RotationAlertDisplay.startButton), "開始ボタン", "Start button");
                Field(nameof(RotationAlertDisplay.runControlButtons), "進行用ボタン", "Run controls");
                Field(nameof(RotationAlertDisplay.settingButtons), "設定用ボタン", "Setting buttons");
                Field(nameof(RotationAlertDisplay.startButtonLabel), "開始ボタンの文字", "Start button label");
                Field(nameof(RotationAlertDisplay.pauseButtonLabel), "一時停止ボタンの文字", "Pause button label");
                Field(nameof(RotationAlertDisplay.skipButtonLabel), "次へボタンの文字", "Skip button label");
                Field(nameof(RotationAlertDisplay.resetButtonLabel), "リセットボタンの文字", "Reset button label");
                Field(nameof(RotationAlertDisplay.muteButtonLabel), "ミュートボタンの文字", "Mute button label");
            }
        }
    }

    [CustomEditor(typeof(RotationAlertShaderBridge))]
    [CanEditMultipleObjects]
    internal sealed class RotationAlertShaderBridgeInspector : RotationAlertInspector
    {
        protected override void DrawSettings()
        {
            Hint("ワールドやアバターのシェーダーにタイマーの進行状況を渡します。",
                "Publishes timer state for world and avatar shaders.");
            if (!Foldout("references", "詳細 · シェーダー連携", "Advanced · Shader integration")) return;
            using (new EditorGUI.IndentLevelScope())
                Field(nameof(RotationAlertShaderBridge.core), "参照するタイマー", "Timer source");
        }
    }
}
#endif
