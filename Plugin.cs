using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using PotionCraft.ManagersSystem;
using PotionCraft.ManagersSystem.Cursor;
using PotionCraft.ManagersSystem.Input.ControlProviders;
using PotionCraft.ObjectBased.Bellows;
using PotionCraft.ObjectBased.Cauldron;
using PotionCraft.ObjectBased.InteractiveItem;
using PotionCraft.ObjectBased.Ladle;
using PotionCraft.ObjectBased.Mortar;
using PotionCraft.ObjectBased.Pestle;
using PotionCraft.ObjectBased.Salt;
using PotionCraft.ObjectBased.Spoon;
using PotionCraft.ObjectBased.Stack;
using PotionCraft.ObjectBased.Stack.StackItem;
using PotionCraft.ScriptableObjects.Salts;
using PotionCraft.Settings;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PotionCraftKeyAssist
{
    [BepInPlugin(Guid, PluginName, Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "local.potioncraft.keyassist";
        public const string PluginName = "Potion Craft Key Assist";
        public const string Version = "1.0.3";

        public static Plugin Instance { get; private set; }

        private enum ActiveMode
        {
            None,
            Stir,
            Grind,
            Bellows,
            Ladle,
            Salt
        }

        private Harmony _harmony;

        // Config - hotkeys
        private ConfigEntry<Key> _stirKey;
        private ConfigEntry<Key> _grindKey;
        private ConfigEntry<Key> _bellowsKey;
        private ConfigEntry<Key> _ladleKey;
        private ConfigEntry<Key> _saltVoidKey;
        private ConfigEntry<Key> _saltMoonKey;
        private ConfigEntry<Key> _saltSunKey;
        private ConfigEntry<Key> _saltLifeKey;
        private ConfigEntry<Key> _saltPhilosophersKey;
        private ConfigEntry<Key> _menuKey;

        // Config - tuning
        private ConfigEntry<float> _stirAmplitude;
        private ConfigEntry<float> _stirFrequency;
        private ConfigEntry<float> _grindRadiusX;
        private ConfigEntry<float> _grindRadiusY;
        private ConfigEntry<float> _grindStartFrequency;
        private ConfigEntry<float> _grindMaxFrequency;
        private ConfigEntry<float> _grindRampSeconds;
        private ConfigEntry<float> _grindLeafStartInterval;
        private ConfigEntry<float> _grindLeafMinInterval;
        private ConfigEntry<float> _grindPileDuration;
        private ConfigEntry<float> _bellowsFrequency;
        private ConfigEntry<bool> _logGeometry;

        // Runtime state
        private ActiveMode _mode = ActiveMode.None;
        private InteractiveItem _target;
        private float _elapsed;
        private Vector2 _syntheticWorld;
        private bool _syntheticActive;

        private Vector2 _pivotOffset;

        // Stir geometry
        private Vector2 _stirBaseEffective;
        private float _stirAmp;
        private float _stirFreq;

        // Grind geometry
        private Vector2 _grindBaseEffective;
        private float _grindRx;
        private float _grindRy;
        private float _grindPhase;
        private float _grindLeafTimer;
        private float _grindPileElapsed;
        private float _grindPileStartTicks;

        // Bellows geometry
        private float _bellowsX;
        private float _bellowsGrabOffset;
        private float _bellowsStartEffY;
        private float _bellowsFarEffY;
        private float _bellowsFreq;

        // Ladle geometry
        private float _ladleX;
        private float _ladleGrabOffset;
        private float _ladleTargetEffY;
        private bool _ladleFullPourLogged;

        // Salt state (no synthetic cursor: the real mouse drives the rate while the key holds the salt)
        private ConfigEntry<Key> _saltKey;
        private SaltType _saltType;

        // Rebinding UI state
        private class KeyAction
        {
            public string Id;
            public string Label;
            public ConfigEntry<Key> Entry;
            public Key DefaultKey;
        }

        private struct UiHit
        {
            public string Id;
            public Rect Rect;
        }

        private readonly List<KeyAction> _actions = new List<KeyAction>();
        private readonly Dictionary<Key, List<string>> _gameReserved = new Dictionary<Key, List<string>>();
        private readonly Dictionary<Key, List<string>> _otherModReserved = new Dictionary<Key, List<string>>();
        // Keys the user explicitly allowed despite being referenced elsewhere: digits 1-9 are only
        // used by dialog answer selection / debug time-scale combos, and Q is TweakWizard's
        // edge-snapping key; none of them interfere with normal brewing.
        private static readonly HashSet<Key> AllowedConflictKeys = new HashSet<Key>
        {
            Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5,
            Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9, Key.Q
        };
        private bool _uiOpen;
        private int _captureIndex = -1;
        private string _statusMessage = "";
        private bool _statusIsError;
        private int _suppressInputUntilFrame = -1;
        private readonly List<UiHit> _uiRects = new List<UiHit>();

        private Font _uiFont;
        private GUIStyle _panelStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _hintStyle;
        private GUIStyle _hintErrorStyle;
        private GUIStyle _buttonStyle;
        private GUIStyle _buttonHoverStyle;
        private GUIStyle _captureStyle;
        private GUIStyle _statusStyle;
        private GUIStyle _statusErrorStyle;
        private Texture2D _texPanel;
        private Texture2D _texButton;
        private Texture2D _texButtonHover;
        private Texture2D _texCapture;
        private bool _stylesReady;

        private void Awake()
        {
            Instance = this;
            KeepAlive();

            _stirKey = Config.Bind("Hotkeys", "StirKey", Key.Q, "按住：自动来回搅拌（勺子）");
            _grindKey = Config.Bind("Hotkeys", "GrindKey", Key.E, "按住：自动研磨（研杵）");
            _bellowsKey = Config.Bind("Hotkeys", "BellowsKey", Key.X, "按住：自动鼓风加热（鼓风机）");
            _ladleKey = Config.Bind("Hotkeys", "LadleKey", Key.Z, "按住：自动舀出基底（水/酒/油）并满速添加");
            _saltVoidKey = Config.Bind("Hotkeys", "SaltVoidKey", Key.Digit1, "按住：抓住虚空之盐，移动鼠标控制添加速率");
            _saltMoonKey = Config.Bind("Hotkeys", "SaltMoonKey", Key.Digit2, "按住：抓住月光之盐，移动鼠标控制添加速率");
            _saltSunKey = Config.Bind("Hotkeys", "SaltSunKey", Key.Digit3, "按住：抓住太阳之盐，移动鼠标控制添加速率");
            _saltLifeKey = Config.Bind("Hotkeys", "SaltLifeKey", Key.Digit4, "按住：抓住生命之盐，移动鼠标控制添加速率");
            _saltPhilosophersKey = Config.Bind("Hotkeys", "SaltPhilosophersKey", Key.Digit5, "按住：抓住贤者之盐，移动鼠标控制添加速率");
            _menuKey = Config.Bind("Hotkeys", "MenuKey", Key.Home, "打开/关闭本 mod 的按键设置界面");

            AddAction("menu", "设置界面开关", _menuKey);
            AddAction("stir", "自动搅拌", _stirKey);
            AddAction("grind", "自动研磨", _grindKey);
            AddAction("bellows", "自动鼓风加热", _bellowsKey);
            AddAction("ladle", "自动加基底", _ladleKey);
            AddAction("saltVoid", "虚空之盐", _saltVoidKey);
            AddAction("saltMoon", "月光之盐", _saltMoonKey);
            AddAction("saltSun", "太阳之盐", _saltSunKey);
            AddAction("saltLife", "生命之盐", _saltLifeKey);
            AddAction("saltPhilosophers", "贤者之盐", _saltPhilosophersKey);

            _stirAmplitude = Config.Bind("Stir", "Amplitude", 0.85f, "搅拌时左右摆动幅度（世界单位，游戏默认上限 1.1）");
            _stirFrequency = Config.Bind("Stir", "Frequency", 1.5f, "搅拌往返频率（次/秒）");

            _grindRadiusX = Config.Bind("Grind", "RadiusX", 0.30f, "研磨绕圈水平半径（世界单位）");
            _grindRadiusY = Config.Bind("Grind", "RadiusY", 0.20f, "研磨绕圈垂直半径（世界单位）");
            _grindStartFrequency = Config.Bind("Grind", "StartFrequency", 1.5f, "刚按住时的研磨绕圈频率（圈/秒）");
            _grindMaxFrequency = Config.Bind("Grind", "MaxFrequency", 7.0f, "速度升满后的研磨绕圈频率（圈/秒）");
            _grindRampSeconds = Config.Bind("Grind", "RampSeconds", 0.5f, "从慢速加速到满速所需时间（秒）");
            _grindLeafStartInterval = Config.Bind("Grind", "LeafStartInterval", 0.12f, "刚开始时每次研磨叶片阶段的间隔（秒）");
            _grindLeafMinInterval = Config.Bind("Grind", "LeafMinInterval", 0.04f, "加速后每次研磨叶片阶段的最小间隔（秒）");
            _grindPileDuration = Config.Bind("Grind", "PileDuration", 1.5f, "叶片磨完后把粉末磨满所需时间（秒）");

            _bellowsFrequency = Config.Bind("Bellows", "Frequency", 1.5f, "鼓风按压往返频率（次/秒）");
            _logGeometry = Config.Bind("Debug", "LogGeometry", true, "启动加热/搅拌/研磨时输出几何参数日志");

            _harmony = new Harmony(Guid);
            var original = AccessTools.Method(typeof(SystemCursorPositionUpdater), nameof(SystemCursorPositionUpdater.UpdateCursorPosition));
            if (original == null)
            {
                Logger.LogError("找不到 SystemCursorPositionUpdater.UpdateCursorPosition，mod 未生效。");
                return;
            }
            _harmony.Patch(original, prefix: new HarmonyMethod(typeof(Plugin), nameof(UpdateCursorPositionPrefix)));

            // While the ladle is being held by the automation, force the stream to full thickness so
            // the base liquid is always added at the maximum pouring speed.
            var pouringUpdate = AccessTools.Method(typeof(WaterStream), "UpdatePouringValue");
            if (pouringUpdate != null)
            {
                _harmony.Patch(pouringUpdate, postfix: new HarmonyMethod(typeof(Plugin), nameof(ForceLadlePouringPostfix)));
                Logger.LogInfo("Ladle full-pour patch applied.");
            }
            else
            {
                Logger.LogWarning("找不到 WaterStream.UpdatePouringValue，满速加基底将退化为普通倾倒。");
            }

            // While the automation owns the cursor, ignore real left-button presses/releases so they
            // cannot steal or release the item we are controlling.
            var primaryDown = AccessTools.Method(typeof(CursorManager), "OnCursorPrimaryDowned");
            var primaryUp = AccessTools.Method(typeof(CursorManager), "OnCursorPrimaryUpped");
            var block = new HarmonyMethod(typeof(Plugin), nameof(BlockPrimaryWhileAutomating));
            if (primaryDown != null)
            {
                _harmony.Patch(primaryDown, prefix: block);
            }
            if (primaryUp != null)
            {
                _harmony.Patch(primaryUp, prefix: block);
            }

            // While the rebinding UI is open, freeze the game's own keyboard command processing so
            // captured keys cannot trigger game actions (e.g. spellbook, quick save/load).
            var inputUpdate = AccessTools.Method(typeof(PotionCraft.ManagersSystem.Input.InputManager), "OrderedUpdate");
            if (inputUpdate != null)
            {
                _harmony.Patch(inputUpdate, prefix: new HarmonyMethod(typeof(Plugin), nameof(SuppressGameInput)));
            }
            Logger.LogInfo("Potion Craft Key Assist loaded. Stir=" + _stirKey.Value + ", Grind=" + _grindKey.Value + ", Bellows=" + _bellowsKey.Value + ", Ladle=" + _ladleKey.Value +
                ", SaltVoid=" + _saltVoidKey.Value + ", SaltMoon=" + _saltMoonKey.Value + ", SaltSun=" + _saltSunKey.Value + ", SaltLife=" + _saltLifeKey.Value + ", SaltPhilosophers=" + _saltPhilosophersKey.Value + ", Menu=" + _menuKey.Value);
        }

        private void AddAction(string id, string label, ConfigEntry<Key> entry)
        {
            _actions.Add(new KeyAction { Id = id, Label = label, Entry = entry, DefaultKey = (Key)entry.DefaultValue });
        }

        private void OnDestroy()
        {
            try
            {
                StopAutomation(release: true);
            }
            catch (Exception e)
            {
                Logger.LogWarning("OnDestroy cleanup: " + e.Message);
            }
            _harmony?.UnpatchSelf();
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private static bool UpdateCursorPositionPrefix(ref Vector2 __result)
        {
            var p = Instance;
            if (p != null && p._syntheticActive)
            {
                __result = p._syntheticWorld;
                return false;
            }
            return true;
        }

        private static void ForceLadlePouringPostfix(WaterStream __instance)
        {
            var p = Instance;
            if (p == null || p._mode != ActiveMode.Ladle || p._target == null)
            {
                return;
            }
            var ladle = Managers.Ingredient != null ? Managers.Ingredient.ladle : null;
            if (ladle == null || ladle.waterStream != __instance)
            {
                return;
            }
            if (!__instance.isPouring || GetField<object>(__instance, "currentAnimator") == null)
            {
                return;
            }
            if (__instance.Pouring < 0.999f)
            {
                if (!p._ladleFullPourLogged)
                {
                    p._ladleFullPourLogged = true;
                    p.Logger.LogInfo($"Ladle full pour forced (natural pouring={__instance.Pouring:F2}).");
                }
                __instance.Pouring = 1f;
            }
        }

        private static bool BlockPrimaryWhileAutomating()
        {
            var p = Instance;
            return p == null || (p._mode == ActiveMode.None && !p._uiOpen);
        }

        private static bool SuppressGameInput()
        {
            var p = Instance;
            if (p == null)
            {
                return true;
            }
            return !p._uiOpen && Time.frameCount > p._suppressInputUntilFrame;
        }

        private void Update()
        {
            if (Keyboard.current == null || Mouse.current == null)
            {
                return;
            }

            if (_uiOpen)
            {
                UpdateUiInput();
                return;
            }

            // Open the rebinding UI. Only outside game menus, so clicks on the panel cannot fall
            // through to menu buttons underneath.
            if (Managers.Menu != null && !Managers.Menu.IsMenuOpened && _menuKey.Value != Key.None &&
                Keyboard.current[_menuKey.Value].wasPressedThisFrame)
            {
                if (_mode != ActiveMode.None)
                {
                    StopAutomation(release: true);
                }
                OpenUi();
                return;
            }

            if (_mode == ActiveMode.None)
            {
                if (!IsGameReady())
                {
                    return;
                }
                if (Managers.Cursor.IsGrabbingItem)
                {
                    return;
                }
                if (Keyboard.current == null || Mouse.current == null || Mouse.current.leftButton.isPressed)
                {
                    return;
                }
                TryStartFromKeys();
                return;
            }

            // Active: validate that automation may continue.
            if (!IsGameReady() || !IsModeKeyPressed(_mode))
            {
                StopAutomation(release: true);
                return;
            }
            if (_target == null || Managers.Cursor.grabbedInteractiveItem != _target)
            {
                // Target was released by the game (e.g. the player clicked); just stop.
                StopAutomation(release: false);
                return;
            }

            // Salt mode: the salt already follows the real mouse; only keep it held while the key is down.
            if (_mode == ActiveMode.Salt)
            {
                return;
            }

            _elapsed += Time.deltaTime;
            if (_mode == ActiveMode.Grind)
            {
                float freq = Mathf.Lerp(_grindStartFrequency.Value, _grindMaxFrequency.Value, GrindRamp());
                _grindPhase += 2f * Mathf.PI * Mathf.Max(freq, 0.1f) * Time.deltaTime;
            }
            UpdateSyntheticPosition();
            ApplySyntheticPosition();
            if (_mode == ActiveMode.Grind)
            {
                DriveGrind(Time.deltaTime);
            }
        }

        private void TryStartFromKeys()
        {
            if (IsKeyPressed(_stirKey.Value))
            {
                if (TryStartStir())
                {
                    return;
                }
                if (Keyboard.current[_stirKey.Value].wasPressedThisFrame)
                {
                    Logger.LogInfo("搅拌未启动：勺子不在坩埚内 / 教程锁定 / 未使用键鼠控制。");
                }
            }
            if (IsKeyPressed(_grindKey.Value))
            {
                if (TryStartGrind())
                {
                    return;
                }
                if (Keyboard.current[_grindKey.Value].wasPressedThisFrame)
                {
                    Logger.LogInfo("研磨未启动：研杵不在研钵中 / 研钵无原料 / 教程锁定。");
                }
            }
            if (IsKeyPressed(_bellowsKey.Value))
            {
                if (TryStartBellows())
                {
                    return;
                }
                if (Keyboard.current[_bellowsKey.Value].wasPressedThisFrame)
                {
                    Logger.LogInfo("鼓风未启动：鼓风机不可用（教程锁定等）或几何参数异常。");
                }
            }
            if (IsKeyPressed(_ladleKey.Value))
            {
                if (TryStartLadle())
                {
                    return;
                }
                if (Keyboard.current[_ladleKey.Value].wasPressedThisFrame)
                {
                    Logger.LogInfo("加基底未启动：瓢不可用（教程锁定等）或几何参数异常。");
                }
            }
            if (TryStartSaltKey(_saltVoidKey, SaltType.VoidSalt))
            {
                return;
            }
            if (TryStartSaltKey(_saltMoonKey, SaltType.MoonSalt))
            {
                return;
            }
            if (TryStartSaltKey(_saltSunKey, SaltType.SunSalt))
            {
                return;
            }
            if (TryStartSaltKey(_saltLifeKey, SaltType.LifeSalt))
            {
                return;
            }
            if (TryStartSaltKey(_saltPhilosophersKey, SaltType.PhilosophersSalt))
            {
                return;
            }
        }

        private bool TryStartSaltKey(ConfigEntry<Key> keyEntry, SaltType type)
        {
            Key key = keyEntry.Value;
            if (!IsKeyPressed(key))
            {
                return false;
            }
            if (TryStartSalt(keyEntry, type))
            {
                return true;
            }
            if (Keyboard.current != null && Keyboard.current[key].wasPressedThisFrame)
            {
                Logger.LogInfo($"盐未启动（{type}）：背包里没有这种盐 / 未使用键鼠控制 / 物品被锁定。");
            }
            return false;
        }

        private bool IsKeyPressed(Key key)
        {
            if (key == Key.None || Keyboard.current == null)
            {
                return false;
            }
            return Keyboard.current[key].isPressed;
        }

        private bool IsModeKeyPressed(ActiveMode mode)
        {
            switch (mode)
            {
                case ActiveMode.Stir:
                    return IsKeyPressed(_stirKey.Value);
                case ActiveMode.Grind:
                    return IsKeyPressed(_grindKey.Value);
                case ActiveMode.Bellows:
                    return IsKeyPressed(_bellowsKey.Value);
                case ActiveMode.Ladle:
                    return IsKeyPressed(_ladleKey.Value);
                case ActiveMode.Salt:
                    return IsKeyPressed(_saltKey != null ? _saltKey.Value : Key.None);
                default:
                    return false;
            }
        }

        private bool IsGameReady()
        {
            try
            {
                if (Keyboard.current == null)
                {
                    return false;
                }
                if (Managers.Input == null || Managers.Cursor == null || Managers.Ingredient == null || Managers.Menu == null ||
                    Managers.Debug == null || Managers.Environment == null || Managers.SaveLoad == null)
                {
                    return false;
                }
                if (Managers.Menu.IsMenuOpened)
                {
                    return false;
                }
                if (Managers.Input.HasInputGotToBeDisabled())
                {
                    return false;
                }
                if (!(Managers.Input.controlsProvider is KeyboardMouse))
                {
                    return false;
                }
                return true;
            }
            catch (Exception e)
            {
                Logger.LogWarning("IsGameReady: " + e.Message);
                return false;
            }
        }

        // ------------------------------------------------------------------
        // Stir (spoon)
        // ------------------------------------------------------------------
        private bool TryStartStir()
        {
            var spoon = Managers.Ingredient.spoon;
            var cauldron = Managers.Ingredient.cauldron;
            if (spoon == null || cauldron == null || spoon.LockedByTutorial || !spoon.SpoonInCauldronPhysics)
            {
                return false;
            }

            Vector2 pivotOffset = Settings<CursorManagerSettings>.Asset.pivotOffset;
            Vector2 grabEffective = spoon.transform.position;
            if (!BeginGrab(spoon, grabEffective - pivotOffset))
            {
                return false;
            }

            _pivotOffset = pivotOffset;

            Vector2 cauldronPos = cauldron.transform.position;
            Vector2 baseEffective = new Vector2(cauldronPos.x, cauldronPos.y + spoon.settings.minYSpoonPosition - 0.05f);
            _stirBaseEffective = baseEffective;
            _stirAmp = Mathf.Min(_stirAmplitude.Value, spoon.settings.maxSpoonXMovementDistance * 0.95f);
            _stirAmp = Mathf.Max(_stirAmp, 0.1f);
            _stirFreq = Mathf.Max(_stirFrequency.Value, 0.05f);

            // Make the first MoveTo() delta clean and center xDistanceToCauldron at zero.
            SetField(spoon, "xDistanceToCauldron", 0f);
            SetField(spoon, "previousCursorWorldPosition", baseEffective);

            _mode = ActiveMode.Stir;
            _target = spoon;
            _elapsed = 0f;
            UpdateSyntheticPosition();
            ApplySyntheticPosition();

            if (_logGeometry.Value)
            {
                Vector2 sp = spoon.transform.position;
                Logger.LogInfo($"Stir start: spoon={sp} cauldron={cauldronPos} minY={spoon.settings.minYSpoonPosition} maxX={spoon.settings.maxSpoonXMovementDistance} amp={_stirAmp} freq={_stirFreq}");
            }
            return true;
        }

        // ------------------------------------------------------------------
        // Grind (pestle)
        // ------------------------------------------------------------------
        private bool TryStartGrind()
        {
            var pestle = Managers.Ingredient.pestle;
            var mortar = Managers.Ingredient.mortar;
            if (pestle == null || mortar == null || pestle.LockedByTutorial || !pestle.PestleInMortar || mortar.ContainedStack == null)
            {
                return false;
            }

            Vector2 pivotOffset = Settings<CursorManagerSettings>.Asset.pivotOffset;
            Vector2 anchor = pestle.transform.position;
            if (!BeginGrab(pestle, anchor - pivotOffset))
            {
                return false;
            }

            _pivotOffset = pivotOffset;

            Bounds zone = mortar.GetPestleMovingZone();
            float rx = Mathf.Min(_grindRadiusX.Value, Mathf.Max(zone.extents.x * 0.6f, 0.05f));
            float ry = Mathf.Min(_grindRadiusY.Value, Mathf.Max(zone.extents.y * 0.4f, 0.05f));
            _grindBaseEffective = anchor;
            _grindRx = Mathf.Max(rx, 0.05f);
            _grindRy = Mathf.Max(ry, 0.03f);
            _grindPhase = 0f;
            _grindLeafTimer = 0.05f;
            _grindPileElapsed = 0f;
            _grindPileStartTicks = -1f;

            _mode = ActiveMode.Grind;
            _target = pestle;
            _elapsed = 0f;
            UpdateSyntheticPosition();
            ApplySyntheticPosition();

            if (_logGeometry.Value)
            {
                Logger.LogInfo($"Grind start: pestle={anchor} zoneCenter={zone.center} zoneExtents={zone.extents} rx={_grindRx} ry={_grindRy} startFreq={_grindStartFrequency.Value} maxFreq={_grindMaxFrequency.Value}");
            }
            return true;
        }

        private float GrindRamp()
        {
            float rampSeconds = _grindRampSeconds.Value;
            if (rampSeconds <= 0.001f)
            {
                return 1f;
            }
            return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_elapsed / rampSeconds));
        }

        // Directly drives the game's own grind progression while the key is held, so the grind
        // doesn't depend on the synthetic cursor happening to overlap the grinding colliders.
        // Speed starts slower and ramps up; leaves are ground first, then the powder pile.
        private void DriveGrind(float dt)
        {
            var mortar = Managers.Ingredient != null ? Managers.Ingredient.mortar : null;
            Stack stack = mortar != null ? mortar.ContainedStack : null;
            if (stack == null)
            {
                return;
            }

            float ramp = GrindRamp();
            List<IngredientFromStack> leaves = stack.itemsFromThisStack
                .OfType<IngredientFromStack>()
                .Where(leaf => leaf != null && !leaf.IsDestroyed)
                .ToList();

            if (leaves.Count > 0)
            {
                _grindLeafTimer -= dt;
                if (_grindLeafTimer <= 0f)
                {
                    foreach (var leaf in leaves)
                    {
                        if (leaf == null || leaf.IsDestroyed)
                        {
                            continue;
                        }
                        leaf.TryToGrind();
                    }
                    float interval = Mathf.Lerp(_grindLeafStartInterval.Value, _grindLeafMinInterval.Value, ramp);
                    _grindLeafTimer = Mathf.Max(interval, 0.02f);
                }
                return;
            }

            SubstanceGrinding grinding = stack.substanceGrinding;
            if (grinding == null)
            {
                return;
            }

            int totalTicks = GetProperty<int>(grinding, "GrindTicksToFullGrind");
            if (totalTicks <= 0)
            {
                return;
            }

            if (_grindPileStartTicks < 0f)
            {
                _grindPileStartTicks = GetField<float>(grinding, "grindTicksPerformed");
                _grindPileElapsed = 0f;
            }

            _grindPileElapsed += dt;
            float duration = Mathf.Max(_grindPileDuration.Value, 0.1f);
            float u = Mathf.Clamp01(_grindPileElapsed / duration);
            float progress = u * u; // ease-in: slow at first, then accelerates
            float desired = Mathf.Lerp(_grindPileStartTicks, totalTicks, progress);
            float current = GetField<float>(grinding, "grindTicksPerformed");
            int add = (int)Mathf.Floor(desired - current + 0.0001f);
            if (add <= 0)
            {
                return;
            }

            // One call adds one tick when we satisfy the game's one-tick speed threshold. Bypass
            // the internal 0.01s spacing so the ramp is framerate-independent and fast enough.
            for (int i = 0; i < add; i++)
            {
                SetField(grinding, "lastGrindTime", -999f);
                grinding.TryToGrind(25f, 300f);
            }
        }

        // ------------------------------------------------------------------
        // Bellows
        // ------------------------------------------------------------------
        private bool TryStartBellows()
        {
            var bellows = Managers.Ingredient.bellows;
            var coals = Managers.Ingredient.coals;
            if (bellows == null || coals == null || coals.top == null || bellows.LockedByTutorial)
            {
                return false;
            }

            Transform rotatablePart = GetField<Transform>(bellows, "rotatablePart");
            if (rotatablePart == null)
            {
                return false;
            }

            // Use the game's own gamepad grab anchor: moving-zone centre shifted by the bellows
            // transform. Grabbing at coals.top (the pivot itself) gives shoulder == 0, so the
            // rotation range collapses and the bellows only twitch once.
            Bounds movingZone = bellows.GetMovingZone();
            Vector2 pivotPos = rotatablePart.position;
            Vector2 grabPos = (Vector2)bellows.transform.position + (Vector2)movingZone.center;
            if (Mathf.Abs(grabPos.x - pivotPos.x) < 0.15f)
            {
                float upAngleDeg = GetField<float>(bellows, "upAngle");
                float rad = upAngleDeg * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                float radius = Mathf.Max(movingZone.extents.x, 0.5f);
                grabPos = pivotPos + dir * radius;
            }

            if (!BeginGrab(bellows, grabPos))
            {
                return false;
            }

            float grabOffset = GetField<float>(bellows, "grabOffset");
            float minY = GetField<float>(bellows, "minYPosition");
            float maxY = GetField<float>(bellows, "maxYPosition");
            float initialEffY = grabPos.y + grabOffset;
            float startEffY = Mathf.Abs(initialEffY - minY) <= Mathf.Abs(initialEffY - maxY) ? minY : maxY;
            float farEffY = startEffY == minY ? maxY : minY;
            float travel = Mathf.Abs(farEffY - startEffY);
            if (travel < 0.02f)
            {
                Logger.LogWarning($"Bellows geometry travel too small: grab={grabPos} grabOffset={grabOffset} minY={minY} maxY={maxY} pivot={rotatablePart.position} zoneCenter={movingZone.center} zoneExtents={movingZone.extents}");
                StopAutomation(release: true);
                return false;
            }

            _bellowsX = grabPos.x;
            _bellowsGrabOffset = grabOffset;
            _bellowsStartEffY = startEffY;
            _bellowsFarEffY = farEffY;
            _bellowsFreq = Mathf.Max(_bellowsFrequency.Value, 0.1f);

            _mode = ActiveMode.Bellows;
            _target = bellows;
            _elapsed = 0f;
            UpdateSyntheticPosition();
            ApplySyntheticPosition();

            if (_logGeometry.Value)
            {
                float upAngle = GetField<float>(bellows, "upAngle");
                float downAngle = GetField<float>(bellows, "downAngle");
                float shoulder = GetField<float>(bellows, "shoulder");
                Logger.LogInfo($"Bellows start: grab={grabPos} pivot={rotatablePart.position} zoneCenter={movingZone.center} zoneExtents={movingZone.extents} up={upAngle} down={downAngle} shoulder={shoulder} grabOffset={grabOffset} minY={minY} maxY={maxY} travel={travel} freq={_bellowsFreq}");
            }
            return true;
        }

        // ------------------------------------------------------------------
        // Ladle (base liquid: water / wine / oil)
        // ------------------------------------------------------------------
        private bool TryStartLadle()
        {
            var ladle = Managers.Ingredient.ladle;
            if (ladle == null || ladle.LockedByTutorial)
            {
                return false;
            }

            Transform rotatablePart = GetField<Transform>(ladle, "rotatablePart");
            if (rotatablePart == null)
            {
                return false;
            }

            // Same grab anchor the game uses for the gamepad stick: moving-zone centre shifted by
            // the ladle transform.
            Bounds movingZone = ladle.GetMovingZone();
            Vector2 pivotPos = rotatablePart.position;
            Vector2 grabPos = (Vector2)ladle.transform.position + (Vector2)movingZone.center;
            if (Mathf.Abs(grabPos.x - pivotPos.x) < 0.15f)
            {
                float radius = Mathf.Max(movingZone.extents.x, 0.5f);
                grabPos = pivotPos + new Vector2(radius, 0f);
            }

            if (!BeginGrab(ladle, grabPos))
            {
                return false;
            }

            float grabOffset = GetField<float>(ladle, "grabOffset");
            float minY = GetField<float>(ladle, "minYPosition");
            float maxY = GetField<float>(ladle, "maxYPosition");
            // maxYPosition corresponds to upAngle (fully raised ladle), which gives the maximum
            // pouring thickness and therefore the fastest liquid addition.
            float targetEffY = maxY;
            float initialEffY = grabPos.y + grabOffset;
            float travel = Mathf.Abs(targetEffY - initialEffY);
            if (travel < 0.02f)
            {
                Logger.LogWarning($"Ladle geometry travel too small: grab={grabPos} grabOffset={grabOffset} minY={minY} maxY={maxY} pivot={pivotPos} zoneCenter={movingZone.center} zoneExtents={movingZone.extents}");
                StopAutomation(release: true);
                return false;
            }

            _ladleX = grabPos.x;
            _ladleGrabOffset = grabOffset;
            _ladleTargetEffY = targetEffY;
            _ladleFullPourLogged = false;

            _mode = ActiveMode.Ladle;
            _target = ladle;
            _elapsed = 0f;
            UpdateSyntheticPosition();
            ApplySyntheticPosition();

            if (_logGeometry.Value)
            {
                float upAngle = GetField<float>(ladle, "upAngle");
                float downAngle = GetField<float>(ladle, "downAngle");
                float shoulder = GetField<float>(ladle, "shoulder");
                Logger.LogInfo($"Ladle start: grab={grabPos} pivot={pivotPos} zoneCenter={movingZone.center} zoneExtents={movingZone.extents} up={upAngle} down={downAngle} shoulder={shoulder} grabOffset={grabOffset} minY={minY} maxY={maxY} travel={travel}");
            }
            return true;
        }

        // ------------------------------------------------------------------
        // Salts (void / moon / sun / life / philosophers)
        // ------------------------------------------------------------------
        private bool TryStartSalt(ConfigEntry<Key> keyEntry, SaltType type)
        {
            if (Managers.Player == null || Managers.Player.InventoryPanel == null)
            {
                return false;
            }

            Salt salt = Salt.allSalts.FirstOrDefault(s => s != null && s.SaltType == type);
            if (salt == null)
            {
                return false;
            }

            int count = Managers.Player.InventoryPanel.Inventory.GetItemCount(salt);
            if (count <= 0)
            {
                return false;
            }

            // Same path the inventory button uses: spawn the salt at the cursor and grab it.
            // From then on the unmodified real mouse position controls the pouring rate.
            salt.TakeFromInventory(Managers.Player.InventoryPanel);
            if (!(Managers.Cursor.grabbedInteractiveItem is SaltItem saltItem))
            {
                Logger.LogWarning($"Salt grab failed for {type}: grabbed={Managers.Cursor.grabbedInteractiveItem}");
                return false;
            }

            _syntheticActive = false;
            _mode = ActiveMode.Salt;
            _target = saltItem;
            _saltKey = keyEntry;
            _saltType = type;
            _elapsed = 0f;

            Logger.LogInfo($"Salt start: type={type} key={keyEntry.Value} count={count} item={saltItem.name}");
            return true;
        }

        // ------------------------------------------------------------------
        // Shared grab / motion / release
        // ------------------------------------------------------------------
        private bool BeginGrab(InteractiveItem item, Vector2 syntheticWorld)
        {
            _syntheticWorld = syntheticWorld;
            _syntheticActive = true;
            ApplySyntheticPosition();

            Managers.Cursor.GrabItem(item);
            if (Managers.Cursor.grabbedInteractiveItem != item)
            {
                Logger.LogWarning("GrabItem did not stick for " + item.name);
                _syntheticActive = false;
                return false;
            }
            return true;
        }

        private void UpdateSyntheticPosition()
        {
            switch (_mode)
            {
                case ActiveMode.Stir:
                {
                    float x = _stirBaseEffective.x + _stirAmp * Mathf.Sin(2f * Mathf.PI * _stirFreq * _elapsed);
                    _syntheticWorld = new Vector2(x, _stirBaseEffective.y) - _pivotOffset;
                    break;
                }
                case ActiveMode.Grind:
                {
                    float a = _grindPhase;
                    Vector2 eff = _grindBaseEffective + new Vector2(_grindRx * Mathf.Sin(a), _grindRy * (1f - Mathf.Cos(a)));
                    _syntheticWorld = eff - _pivotOffset;
                    break;
                }
                case ActiveMode.Bellows:
                {
                    float k = 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * _bellowsFreq * _elapsed);
                    float effY = Mathf.Lerp(_bellowsStartEffY, _bellowsFarEffY, k);
                    _syntheticWorld = new Vector2(_bellowsX, effY - _bellowsGrabOffset);
                    break;
                }
                case ActiveMode.Ladle:
                {
                    _syntheticWorld = new Vector2(_ladleX, _ladleTargetEffY - _ladleGrabOffset);
                    break;
                }
            }
        }

        private void ApplySyntheticPosition()
        {
            var input = Managers.Input;
            if (input != null && input.controlsProvider != null)
            {
                input.controlsProvider.UpdateCurrentMousePosition();
            }
        }

        private void StopAutomation(bool release)
        {
            ActiveMode mode = _mode;
            InteractiveItem target = _target;
            _mode = ActiveMode.None;
            _target = null;

            if (release && target != null && Managers.Cursor != null && Managers.Cursor.grabbedInteractiveItem == target)
            {
                // Release while the synthetic cursor is still active so the item sees the correct cursor position.
                ApplySyntheticPosition();
                Managers.Cursor.ReleaseItem(false);
            }

            _syntheticActive = false;

            if (mode != ActiveMode.None)
            {
                Logger.LogInfo($"Automation stopped: {mode}");
            }
        }

        // ------------------------------------------------------------------
        // Rebinding UI (IMGUI) - input is read directly from the Input System
        // ------------------------------------------------------------------
        private void OpenUi()
        {
            BuildReservedMaps();
            _uiOpen = true;
            _captureIndex = -1;
            _uiRects.Clear();
            _suppressInputUntilFrame = Time.frameCount;
            SetStatus("点击右侧按键按钮，然后按下新按键。Esc 取消/关闭，再按一次 " + KeyName(_menuKey.Value) + " 关闭。", false);
            Logger.LogInfo("Key Assist UI opened");
        }

        private void CloseUi()
        {
            _uiOpen = false;
            _captureIndex = -1;
            _uiRects.Clear();
            _suppressInputUntilFrame = Time.frameCount;
            Logger.LogInfo("Key Assist UI closed");
        }

        private void SetStatus(string message, bool isError)
        {
            _statusMessage = message ?? "";
            _statusIsError = isError;
        }

        private void UpdateUiInput()
        {
            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (kb == null || mouse == null)
            {
                return;
            }

            if (_captureIndex >= 0)
            {
                if (kb.escapeKey.wasPressedThisFrame)
                {
                    _captureIndex = -1;
                    SetStatus("已取消设置。", false);
                    return;
                }
                foreach (var keyControl in kb.allKeys)
                {
                    if (keyControl == null || !keyControl.wasPressedThisFrame)
                    {
                        continue;
                    }
                    Key key = keyControl.keyCode;
                    if (key == Key.None)
                    {
                        continue;
                    }
                    TryAssignKey(_captureIndex, key);
                    return;
                }
                return;
            }

            if (_menuKey.Value != Key.None && kb[_menuKey.Value].wasPressedThisFrame)
            {
                CloseUi();
                return;
            }
            if (kb.escapeKey.wasPressedThisFrame)
            {
                CloseUi();
                return;
            }

            if (mouse.leftButton.wasPressedThisFrame)
            {
                Vector2 guiMouse = GetGuiMousePosition();
                for (int i = _uiRects.Count - 1; i >= 0; i--)
                {
                    UiHit hit = _uiRects[i];
                    if (!hit.Rect.Contains(guiMouse))
                    {
                        continue;
                    }
                    HandleUiClick(hit.Id);
                    return;
                }
            }
        }

        private void HandleUiClick(string id)
        {
            if (id == "close")
            {
                CloseUi();
                return;
            }
            if (id == "reset")
            {
                ResetDefaults();
                return;
            }
            if (id != null && id.StartsWith("bind:", StringComparison.Ordinal))
            {
                if (int.TryParse(id.Substring(5), out int index) && index >= 0 && index < _actions.Count)
                {
                    _captureIndex = index;
                    SetStatus("请按下新的按键来绑定“" + _actions[index].Label + "”...（Esc 取消）", false);
                }
            }
        }

        private void ResetDefaults()
        {
            foreach (KeyAction action in _actions)
            {
                action.Entry.Value = action.DefaultKey;
            }
            Config.Save();
            _captureIndex = -1;
            SetStatus("已恢复全部默认按键并保存。", false);
            Logger.LogInfo("Rebinding keys reset to defaults");
        }

        private bool TryAssignKey(int index, Key key)
        {
            if (key == Key.None || index < 0 || index >= _actions.Count)
            {
                return false;
            }
            KeyAction action = _actions[index];
            if (_gameReserved.TryGetValue(key, out List<string> gameUsers))
            {
                SetStatus("无法绑定 " + KeyName(key) + "：被游戏按键占用（" + string.Join("、", gameUsers.Take(3)) + "）", true);
                return false;
            }
            if (_otherModReserved.TryGetValue(key, out List<string> modUsers))
            {
                SetStatus("无法绑定 " + KeyName(key) + "：被其它 Mod 占用（" + string.Join("、", modUsers.Take(3)) + "）", true);
                return false;
            }
            for (int i = 0; i < _actions.Count; i++)
            {
                if (i != index && _actions[i].Entry.Value == key)
                {
                    SetStatus("无法绑定 " + KeyName(key) + "：已被本 mod 的“" + _actions[i].Label + "”使用", true);
                    return false;
                }
            }
            action.Entry.Value = key;
            Config.Save();
            _captureIndex = -1;
            SetStatus("已保存：" + action.Label + " = " + KeyName(key), false);
            Logger.LogInfo("Rebound " + action.Label + " to " + key);
            return true;
        }

        private string GetConflictHint(KeyAction action)
        {
            Key key = action.Entry.Value;
            if (key == Key.None)
            {
                return "";
            }
            if (_gameReserved.TryGetValue(key, out List<string> gameUsers))
            {
                return "游戏: " + string.Join("、", gameUsers.Take(2));
            }
            if (_otherModReserved.TryGetValue(key, out List<string> modUsers))
            {
                return "其它Mod: " + string.Join("、", modUsers.Take(2));
            }
            foreach (KeyAction other in _actions)
            {
                if (other != action && other.Entry.Value == key)
                {
                    return "本Mod: " + other.Label;
                }
            }
            return "";
        }

        private static void AddReserved(Dictionary<Key, List<string>> map, Key key, string source)
        {
            if (key == Key.None)
            {
                return;
            }
            if (!map.TryGetValue(key, out List<string> list))
            {
                list = new List<string>();
                map[key] = list;
            }
            if (!list.Contains(source))
            {
                list.Add(source);
            }
        }

        private static Type FindLoadedType(string fullName)
        {
            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = asm.GetType(fullName, false);
                if (t != null)
                {
                    return t;
                }
            }
            return null;
        }

        private void BuildReservedMaps()
        {
            _gameReserved.Clear();
            _otherModReserved.Clear();

            try
            {
                Type commandType = FindLoadedType("PotionCraft.InputSystem.Command");
                Type commandsType = FindLoadedType("PotionCraft.InputSystem.Commands");
                Type keyboardKeyType = FindLoadedType("PotionCraft.InputSystem.KeyboardKey");
                Type newInputWrapperType = FindLoadedType("PotionCraft.InputSystem.NewInputWrapper");
                if (commandType != null && commandsType != null && keyboardKeyType != null && newInputWrapperType != null)
                {
                    RuntimeHelpers.RunClassConstructor(commandsType.TypeHandle);
                    PropertyInfo lookupProp = newInputWrapperType.GetProperty("Lookup", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                    var lookup = lookupProp != null ? lookupProp.GetValue(null) as Dictionary<KeyCode, Key> : null;
                    FieldInfo listField = commandType.GetField("list", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                    var commands = listField != null ? listField.GetValue(null) as System.Collections.IEnumerable : null;
                    if (lookup != null && commands != null)
                    {
                        FieldInfo hotKeysField = commandType.GetField("hotKeys", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                        PropertyInfo nameProp = commandType.GetProperty("Name", BindingFlags.Instance | BindingFlags.Public);
                        FieldInfo keyCodeField = keyboardKeyType.GetField("keyCode", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                        foreach (object cmd in commands)
                        {
                            if (cmd == null)
                            {
                                continue;
                            }
                            string cmdName = nameProp != null ? (nameProp.GetValue(cmd) as string) : cmd.ToString();
                            var hotKeys = hotKeysField != null ? hotKeysField.GetValue(cmd) as Array : null;
                            if (hotKeys == null)
                            {
                                continue;
                            }
                            foreach (object hotKey in hotKeys)
                            {
                                if (hotKey == null)
                                {
                                    continue;
                                }
                                FieldInfo buttonsField = hotKey.GetType().GetField("buttons", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                                var buttons = buttonsField != null ? buttonsField.GetValue(hotKey) as Array : null;
                                if (buttons == null)
                                {
                                    continue;
                                }
                                foreach (object button in buttons)
                                {
                                    if (button == null || !keyboardKeyType.IsInstanceOfType(button))
                                    {
                                        continue;
                                    }
                                    object keyCodeObj = keyCodeField != null ? keyCodeField.GetValue(button) : null;
                                    if (keyCodeObj is KeyCode keyCode && lookup.TryGetValue(keyCode, out Key mappedKey) && mappedKey != Key.None)
                                    {
                                        AddReserved(_gameReserved, mappedKey, cmdName);
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Logger.LogWarning("BuildReservedMaps (game commands): " + e.Message);
            }

            try
            {
                string ownFile = Guid + ".cfg";
                foreach (string file in Directory.GetFiles(Paths.ConfigPath, "*.cfg"))
                {
                    string fileName = Path.GetFileName(file);
                    if (string.Equals(fileName, ownFile, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(fileName, "BepInEx.cfg", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    string source = Path.GetFileNameWithoutExtension(fileName);
                    string section = "";
                    foreach (string raw in File.ReadAllLines(file))
                    {
                        string line = raw.Trim();
                        if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";"))
                        {
                            continue;
                        }
                        if (line.StartsWith("[") && line.EndsWith("]"))
                        {
                            section = line.Substring(1, line.Length - 2);
                            continue;
                        }
                        int eq = line.IndexOf('=');
                        if (eq <= 0)
                        {
                            continue;
                        }
                        string keyName = line.Substring(0, eq).Trim();
                        string value = line.Substring(eq + 1).Trim();
                        if (keyName.IndexOf("key", StringComparison.OrdinalIgnoreCase) < 0 &&
                            keyName.IndexOf("hot", StringComparison.OrdinalIgnoreCase) < 0)
                        {
                            continue;
                        }
                        if (Enum.TryParse(value, true, out Key key) && key != Key.None)
                        {
                            AddReserved(_otherModReserved, key, source + "[" + section + "." + keyName + "]");
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Logger.LogWarning("BuildReservedMaps (config scan): " + e.Message);
            }

            foreach (Key allowed in AllowedConflictKeys)
            {
                _gameReserved.Remove(allowed);
                _otherModReserved.Remove(allowed);
            }
        }

        private static Vector2 GetGuiMousePosition()
        {
            if (Mouse.current == null)
            {
                return new Vector2(-10000f, -10000f);
            }
            Vector2 pos = Mouse.current.position.ReadValue();
            return new Vector2(pos.x, Screen.height - pos.y);
        }

        private static Texture2D MakeTexture(Color color)
        {
            var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            tex.SetPixel(0, 0, color);
            tex.Apply();
            tex.hideFlags = HideFlags.HideAndDontSave;
            return tex;
        }

        private GUIStyle MakeTextStyle(int size, Color color, TextAnchor anchor, bool wrap)
        {
            return new GUIStyle
            {
                font = _uiFont,
                fontSize = size,
                alignment = anchor,
                wordWrap = wrap,
                normal = { textColor = color }
            };
        }

        private GUIStyle MakeButtonStyle(Texture2D background, Color textColor)
        {
            return new GUIStyle
            {
                font = _uiFont,
                fontSize = 16,
                alignment = TextAnchor.MiddleCenter,
                normal = { background = background, textColor = textColor }
            };
        }

        private void EnsureStyles()
        {
            if (_stylesReady)
            {
                return;
            }
            _stylesReady = true;
            _uiFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "Microsoft YaHei UI", "SimHei", "SimSun", "Arial" }, 16);
            if (_uiFont == null)
            {
                _uiFont = Font.CreateDynamicFontFromOSFont("Arial", 16);
            }

            _texPanel = MakeTexture(new Color(0.10f, 0.09f, 0.08f, 0.96f));
            _texButton = MakeTexture(new Color(0.26f, 0.22f, 0.18f, 1f));
            _texButtonHover = MakeTexture(new Color(0.38f, 0.31f, 0.24f, 1f));
            _texCapture = MakeTexture(new Color(0.58f, 0.34f, 0.12f, 1f));

            _panelStyle = new GUIStyle { normal = { background = _texPanel } };
            _titleStyle = MakeTextStyle(21, new Color(0.96f, 0.88f, 0.70f), TextAnchor.MiddleLeft, false);
            _titleStyle.fontStyle = FontStyle.Bold;
            _labelStyle = MakeTextStyle(16, new Color(0.93f, 0.90f, 0.84f), TextAnchor.MiddleLeft, false);
            _hintStyle = MakeTextStyle(13, new Color(0.72f, 0.69f, 0.63f), TextAnchor.MiddleLeft, true);
            _hintErrorStyle = MakeTextStyle(13, new Color(0.95f, 0.45f, 0.40f), TextAnchor.MiddleLeft, false);
            _statusStyle = MakeTextStyle(14, new Color(0.78f, 0.86f, 0.72f), TextAnchor.MiddleLeft, true);
            _statusErrorStyle = MakeTextStyle(14, new Color(0.95f, 0.45f, 0.40f), TextAnchor.MiddleLeft, true);
            _buttonStyle = MakeButtonStyle(_texButton, new Color(0.96f, 0.93f, 0.87f));
            _buttonHoverStyle = MakeButtonStyle(_texButtonHover, new Color(0.96f, 0.93f, 0.87f));
            _captureStyle = MakeButtonStyle(_texCapture, new Color(1f, 0.92f, 0.55f));
        }

        private void OnGUI()
        {
            if (!_uiOpen)
            {
                return;
            }
            EnsureStyles();
            _uiRects.Clear();

            float width = 700f;
            float pad = 22f;
            float rowH = 36f;
            float headerH = 84f;
            float footerH = 92f;
            float height = headerH + _actions.Count * rowH + footerH;
            float x = Mathf.Max((Screen.width - width) * 0.5f, 0f);
            float y = Mathf.Max((Screen.height - height) * 0.5f, 0f);
            Rect window = new Rect(x, y, width, height);
            GUI.Box(window, GUIContent.none, _panelStyle);

            GUI.Label(new Rect(x + pad, y + 10f, width - 2f * pad, 32f), "Potion Craft Key Assist - 按键设置", _titleStyle);
            GUI.Label(new Rect(x + pad, y + 44f, width - 2f * pad, 36f),
                "点击右侧按键名后按下新按键；Esc 取消设置。与游戏或其它 Mod 冲突的按键会被拒绝（数字 1-9 与 Q 已按要求放行）。请在未打开游戏菜单时按 " + KeyName(_menuKey.Value) + " 打开/关闭。", _hintStyle);

            Vector2 mouse = GetGuiMousePosition();
            float rowY = y + headerH;
            for (int i = 0; i < _actions.Count; i++)
            {
                KeyAction action = _actions[i];
                GUI.Label(new Rect(x + pad, rowY, 230f, rowH - 4f), action.Label, _labelStyle);
                Rect btnRect = new Rect(x + pad + 230f, rowY + 3f, 180f, rowH - 10f);
                bool capturing = _captureIndex == i;
                bool hover = !capturing && btnRect.Contains(mouse);
                GUIStyle style = capturing ? _captureStyle : (hover ? _buttonHoverStyle : _buttonStyle);
                string btnText = capturing ? "请按下新按键..." : KeyName(action.Entry.Value);
                GUI.Box(btnRect, btnText, style);
                _uiRects.Add(new UiHit { Id = "bind:" + i, Rect = btnRect });

                string hint = GetConflictHint(action);
                if (!capturing && !string.IsNullOrEmpty(hint))
                {
                    Rect hintRect = new Rect(btnRect.xMax + 12f, rowY, x + width - pad - (btnRect.xMax + 12f), rowH - 4f);
                    GUI.Label(hintRect, "冲突: " + hint, _hintErrorStyle);
                }
                rowY += rowH;
            }

            float footerY = rowY + 10f;
            GUI.Label(new Rect(x + pad, footerY, width - 2f * pad, 40f), _statusMessage, _statusIsError ? _statusErrorStyle : _statusStyle);

            Rect resetRect = new Rect(x + pad, footerY + 46f, 150f, 32f);
            Rect closeRect = new Rect(x + width - pad - 150f, footerY + 46f, 150f, 32f);
            GUI.Box(resetRect, "恢复默认", resetRect.Contains(mouse) ? _buttonHoverStyle : _buttonStyle);
            GUI.Box(closeRect, "关闭", closeRect.Contains(mouse) ? _buttonHoverStyle : _buttonStyle);
            _uiRects.Add(new UiHit { Id = "reset", Rect = resetRect });
            _uiRects.Add(new UiHit { Id = "close", Rect = closeRect });
        }

        private static string KeyName(Key key)
        {
            switch (key)
            {
                case Key.None:
                    return "未设置";
                case Key.LeftShift:
                    return "左Shift";
                case Key.RightShift:
                    return "右Shift";
                case Key.LeftCtrl:
                    return "左Ctrl";
                case Key.RightCtrl:
                    return "右Ctrl";
                case Key.LeftAlt:
                    return "左Alt";
                case Key.LeftMeta:
                    return "左Win";
                case Key.RightMeta:
                    return "右Win";
                case Key.Escape:
                    return "Esc";
                case Key.Space:
                    return "空格";
                case Key.Enter:
                    return "回车";
                case Key.Backspace:
                    return "退格";
                case Key.Tab:
                    return "Tab";
                default:
                    return key.ToString();
            }
        }

        // ------------------------------------------------------------------
        // Reflection helpers
        // ------------------------------------------------------------------
        private static FieldInfo FindField(Type type, string name)
        {
            while (type != null)
            {
                FieldInfo f = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (f != null)
                {
                    return f;
                }
                type = type.BaseType;
            }
            return null;
        }

        private static T GetField<T>(object obj, string name)
        {
            FieldInfo f = FindField(obj.GetType(), name);
            if (f == null)
            {
                throw new MissingFieldException(obj.GetType().Name, name);
            }
            return (T)f.GetValue(obj);
        }

        private static void SetField(object obj, string name, object value)
        {
            FieldInfo f = FindField(obj.GetType(), name);
            if (f == null)
            {
                throw new MissingFieldException(obj.GetType().Name, name);
            }
            f.SetValue(obj, value);
        }

        private static T GetProperty<T>(object obj, string name)
        {
            Type type = obj.GetType();
            PropertyInfo p = null;
            while (type != null)
            {
                p = type.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (p != null)
                {
                    break;
                }
                type = type.BaseType;
            }
            if (p == null)
            {
                throw new MissingMemberException(obj.GetType().Name, name);
            }
            return (T)p.GetValue(obj);
        }

        private void KeepAlive()
        {
            // Plugin MonoBehaviour is owned by BepInEx's chainloader and stays alive.
        }
    }
}
