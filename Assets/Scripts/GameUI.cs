using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MosslightFrontier
{
    public sealed class GameUI : MonoBehaviour
    {
        private static readonly Color Ink = new Color(0.055f, 0.085f, 0.082f);
        private static readonly Color Panel = new Color(0.105f, 0.16f, 0.15f);
        private static readonly Color Card = new Color(0.16f, 0.235f, 0.21f);
        private static readonly Color Moss = new Color(0.46f, 0.68f, 0.53f);
        private static readonly Color Gold = new Color(0.94f, 0.73f, 0.38f);
        private static readonly Color Cream = new Color(0.96f, 0.93f, 0.84f);
        private static readonly Color Muted = new Color(0.73f, 0.79f, 0.72f);

        private GameManager game;
        private string page = "library";
        private string panel = "";
        private string characterName = "";
        private string worldName = "";
        private string selectedCharacterId = "";
        private string selectedWorldId = "";
        private Vector2 panelScroll;
        private Texture2D pixel;
        private Texture2D buttonTexture;
        private Texture2D buttonHoverTexture;
        private Texture2D primaryTexture;
        private Texture2D fieldTexture;
        private Texture2D[] resourceIcons;
        private Sprite[] resourceSprites;
        private GUIStyle titleStyle;
        private GUIStyle subtitleStyle;
        private GUIStyle headingStyle;
        private GUIStyle bodyStyle;
        private GUIStyle smallStyle;
        private GUIStyle buttonStyle;
        private GUIStyle primaryStyle;
        private GUIStyle cardStyle;
        private GUIStyle textStyle;
        private GUIStyle centeredStyle;
        private GUIStyle rightSmallStyle;
        private GUIStyle smallCenteredStyle;
        private GUIStyle damageArrowStyle;
        private GUIStyle promptStyle;
        private GUIStyle keyCapStyle;
        private bool stylesReady;
        private int styledWidth;
        private BossActor boss;
        private string vendorName;
        private NpcKind vendorKind;
        private StationKind stationKind;
        private bool craftingAtStation;
        private float settingsSensitivity = 0.12f;
        private float settingsFieldOfView = 75f;
        private bool settingsDirty;
        private float mapHalfRange = 110f;
        private Vector2 mapListScroll;
        private const float MinimapRange = 55f;

        public bool BossShown => boss != null;
        public bool GameplayInputAllowed => page == "game" && string.IsNullOrEmpty(panel);

        public void Initialize(GameManager owner)
        {
            game = owner;
            settingsSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat("MosslightFrontier.LookSensitivity", 0.12f), 0.04f, 0.32f);
            settingsFieldOfView = Mathf.Clamp(PlayerPrefs.GetFloat("MosslightFrontier.CameraFov", 75f), 60f, 100f);
            pixel = CreateTexture(Color.white);
            buttonTexture = CreateTexture(Card);
            buttonHoverTexture = CreateTexture(new Color(0.26f, 0.38f, 0.31f));
            primaryTexture = CreateTexture(new Color(0.46f, 0.68f, 0.53f));
            fieldTexture = CreateTexture(new Color(0.075f, 0.115f, 0.108f));
            resourceIcons = CreateResourceIcons();
            resourceSprites = new Sprite[resourceIcons.Length];
            for (int i = 0; i < resourceIcons.Length; i++)
                resourceSprites[i] = Sprite.Create(resourceIcons[i], new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 16f);
            DontDestroyOnLoad(gameObject);
        }

        private Texture2D CreateTexture(Color color)
        {
            Texture2D texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            texture.SetPixel(0, 0, color);
            texture.Apply();
            return texture;
        }

        public void ShowLibrary()
        {
            page = "library";
            panel = "";
            craftingAtStation = false;
            boss = null;
            vendorName = null;
            SetCursorMode();
            SelectFirstIfNeeded();
        }

        public void RefreshLibrary() => SelectFirstIfNeeded();

        public void ShowGame()
        {
            page = "game";
            panel = "";
            craftingAtStation = false;
            boss = null;
            vendorName = null;
            SetCursorMode();
        }

        public void SetBoss(BossActor actor) => boss = actor;

        public void OpenVendor(NpcActor npc)
        {
            vendorName = npc != null ? npc.displayName : "Hollowglen Market";
            vendorKind = npc != null ? npc.kind : NpcKind.Trader;
            panel = "vendor";
            panelScroll = Vector2.zero;
            SetCursorMode();
        }

        public void OpenCraftingStation(StationKind kind)
        {
            stationKind = kind;
            craftingAtStation = true;
            panel = "craft";
            panelScroll = Vector2.zero;
            SetCursorMode();
        }

        public void TogglePause()
        {
            if (page != "game") return;
            SaveSettingsIfDirty();
            if (panel == "vendor") game.CloseVendor();
            if (panel == "pause") panel = "";
            else if (panel.Length > 0) panel = "";
            else panel = "pause";
            SetCursorMode();
        }

        private void SelectFirstIfNeeded()
        {
            if (SaveData.Root == null) return;
            if (SaveData.Root.characters.Count == 0) selectedCharacterId = "";
            else if (SaveData.FindCharacter(selectedCharacterId) == null) selectedCharacterId = SaveData.Root.characters[0].id;
            if (SaveData.Root.worlds.Count == 0) selectedWorldId = "";
            else if (SaveData.FindWorld(selectedWorldId) == null) selectedWorldId = SaveData.Root.worlds[0].id;
        }

        private void SetCursorMode()
        {
            bool capture = page == "game" && string.IsNullOrEmpty(panel);
            Cursor.lockState = capture ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !capture;
            Time.timeScale = page != "game" || capture ? 1f : 0f;
        }

        private void Update()
        {
            if (page != "game" || Keyboard.current == null) return;
            Keyboard kb = Keyboard.current;
            if (kb.f1Key.wasPressedThisFrame) TogglePanel("help");
            if (kb.iKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame) TogglePanel("inventory");
            if (kb.cKey.wasPressedThisFrame) TogglePanel("craft");
            if (kb.kKey.wasPressedThisFrame) TogglePanel("skills");
            if (kb.gKey.wasPressedThisFrame) TogglePanel("grimoire");
            if (kb.mKey.wasPressedThisFrame) TogglePanel("map");
            if (kb.jKey.wasPressedThisFrame) TogglePanel("journal");
            if (kb.f3Key.wasPressedThisFrame) TogglePanel("dev");
        }

        private void TogglePanel(string key)
        {
            SaveSettingsIfDirty();
            if (panel == "vendor") game.CloseVendor();
            panel = panel == key ? "" : key;
            craftingAtStation = false;
            panelScroll = Vector2.zero;
            SetCursorMode();
        }

        private void SaveSettingsIfDirty()
        {
            if (!settingsDirty) return;
            PlayerPrefs.Save();
            settingsDirty = false;
        }

        private void EnsureStyles()
        {
            if (stylesReady && styledWidth == Screen.width) return;
            float scale = Mathf.Clamp(Screen.width / 1440f, 0.82f, 1.2f);
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(38 * scale), fontStyle = FontStyle.Bold, normal = { textColor = Cream } };
            subtitleStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(16 * scale), wordWrap = true, normal = { textColor = Muted } };
            headingStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(20 * scale), fontStyle = FontStyle.Bold, wordWrap = true, normal = { textColor = Cream } };
            bodyStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(15 * scale), wordWrap = true, richText = true, normal = { textColor = Cream } };
            smallStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(12 * scale), wordWrap = true, richText = true, normal = { textColor = Muted } };
            buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = Mathf.RoundToInt(14 * scale), fontStyle = FontStyle.Bold, wordWrap = true,
                alignment = TextAnchor.MiddleCenter, padding = new RectOffset(12, 12, 8, 8),
                normal = { textColor = Cream, background = buttonTexture },
                hover = { textColor = Color.white, background = buttonHoverTexture },
                active = { textColor = Cream, background = buttonHoverTexture },
                focused = { textColor = Cream, background = buttonHoverTexture }
            };
            primaryStyle = new GUIStyle(buttonStyle)
            {
                fontSize = Mathf.RoundToInt(16 * scale),
                normal = { textColor = Ink, background = primaryTexture },
                hover = { textColor = Ink, background = primaryTexture },
                active = { textColor = Ink, background = primaryTexture }
            };
            cardStyle = new GUIStyle(GUI.skin.box)
            {
                padding = new RectOffset(14, 14, 10, 10),
                normal = { textColor = Cream, background = buttonTexture }
            };
            textStyle = new GUIStyle(GUI.skin.textField)
            {
                fontSize = Mathf.RoundToInt(15 * scale), padding = new RectOffset(12, 12, 8, 8),
                normal = { textColor = Cream, background = fieldTexture }, focused = { textColor = Cream, background = fieldTexture }
            };
            centeredStyle = new GUIStyle(bodyStyle) { alignment = TextAnchor.MiddleCenter };
            rightSmallStyle = new GUIStyle(smallStyle) { alignment = TextAnchor.MiddleRight };
            smallCenteredStyle = new GUIStyle(smallStyle) { alignment = TextAnchor.MiddleCenter };
            damageArrowStyle = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(30 * scale), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white } };
            promptStyle = new GUIStyle(bodyStyle) { alignment = TextAnchor.MiddleLeft };
            keyCapStyle = new GUIStyle(smallCenteredStyle) { fontStyle = FontStyle.Bold, normal = { textColor = Ink } };
            styledWidth = Screen.width;
            stylesReady = true;
        }

        private void OnGUI()
        {
            if (game == null) return;
            EnsureStyles();
            if (page == "library") DrawLibrary();
            else DrawGame();
        }

        private void DrawLibrary()
        {
            DrawRect(new Rect(0, 0, Screen.width, Screen.height), Ink);
            DrawRect(new Rect(0, 0, Screen.width, Screen.height * 0.38f), new Color(0.12f, 0.18f, 0.15f));
            DrawRect(new Rect(0, 0, 7, Screen.height), Moss);
            float width = Mathf.Min(1020, Screen.width - 36);
            float height = Mathf.Min(735, Screen.height - 32);
            Rect outer = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
            DrawCard(outer, Panel);
            DrawRect(new Rect(outer.x, outer.y, outer.width, 3), Gold);
            GUI.Label(new Rect(outer.x + 30, outer.y + 22, width - 60, 48), "MOSSLIGHT FRONTIER", titleStyle);
            GUI.Label(new Rect(outer.x + 33, outer.y + 72, width - 66, 28), "Gather. Make a home. Walk into the wilds.", subtitleStyle);
            GUI.Label(new Rect(outer.x + 33, outer.y + 105, width - 66, 40), "Your character carries their gear and learned magic between worlds. Each world keeps its own village, resources, and boss progress.", smallStyle);

            float gap = 18;
            float colWidth = (width - 78 - gap) * 0.5f;
            float cardY = outer.y + 153;
            float cardHeight = Mathf.Min(218, height * 0.31f);
            DrawLibraryCard(new Rect(outer.x + 28, cardY, colWidth, cardHeight), true);
            DrawLibraryCard(new Rect(outer.x + 28 + colWidth + gap, cardY, colWidth, cardHeight), false);
            float createY = cardY + cardHeight + 14;
            float createHeight = Mathf.Min(133, height * 0.19f);
            DrawCreateCard(new Rect(outer.x + 28, createY, colWidth, createHeight), true);
            DrawCreateCard(new Rect(outer.x + 28 + colWidth + gap, createY, colWidth, createHeight), false);

            float enterY = outer.y + height - 72;
            if (GUI.Button(new Rect(outer.x + width * 0.29f, enterY, width * 0.42f, 46), "ENTER THE WILDS", primaryStyle))
            {
                if (SaveData.FindCharacter(selectedCharacterId) == null || SaveData.FindWorld(selectedWorldId) == null) return;
                game.EnterWorld(selectedCharacterId, selectedWorldId);
            }
            GUI.Label(new Rect(outer.x + 22, outer.y + height - 23, width - 44, 18), "Saved on this device  ·  Create several characters and worlds, then mix and match them here.", smallStyle);
        }

        private void DrawLibraryCard(Rect rect, bool characterCard)
        {
            DrawCard(rect, Card);
            DrawRect(new Rect(rect.x, rect.y, 4, rect.height), characterCard ? Moss : new Color(0.55f, 0.68f, 0.72f));
            GUI.Label(new Rect(rect.x + 18, rect.y + 14, rect.width - 36, 20), characterCard ? "YOUR CHARACTER" : "YOUR WORLD", smallStyle);
            if (characterCard)
            {
                CharacterData selected = SaveData.FindCharacter(selectedCharacterId);
                if (SaveData.Root.characters.Count > 1)
                {
                    if (GUI.Button(new Rect(rect.x + 12, rect.y + 52, 38, 38), "‹", buttonStyle)) MoveSelection(true, -1);
                    if (GUI.Button(new Rect(rect.x + rect.width - 50, rect.y + 52, 38, 38), "›", buttonStyle)) MoveSelection(true, 1);
                }
                GUI.Label(new Rect(rect.x + 58, rect.y + 49, rect.width - 116, 34), selected != null ? selected.name : "No character yet", headingStyle);
                if (selected != null)
                {
                    GUI.Label(new Rect(rect.x + 58, rect.y + 88, rect.width - 90, 24), "Level " + selected.level + "   ·   " + selected.coins + " coins", bodyStyle);
                    GUI.Label(new Rect(rect.x + 58, rect.y + 119, rect.width - 84, 52), "Permanent revolver  ·  Bound grimoire  ·  " + selected.learnedSpells.Count + " spell page(s)", smallStyle);
                }
                GUI.Label(new Rect(rect.x + 18, rect.y + rect.height - 27, rect.width - 36, 18), SaveData.Root.characters.Count + (SaveData.Root.characters.Count == 1 ? " character saved" : " characters saved"), smallStyle);
            }
            else
            {
                WorldData selected = SaveData.FindWorld(selectedWorldId);
                if (SaveData.Root.worlds.Count > 1)
                {
                    if (GUI.Button(new Rect(rect.x + 12, rect.y + 52, 38, 38), "‹", buttonStyle)) MoveSelection(false, -1);
                    if (GUI.Button(new Rect(rect.x + rect.width - 50, rect.y + 52, 38, 38), "›", buttonStyle)) MoveSelection(false, 1);
                }
                GUI.Label(new Rect(rect.x + 58, rect.y + 49, rect.width - 116, 34), selected != null ? selected.name : "No world yet", headingStyle);
                if (selected != null)
                {
                    GUI.Label(new Rect(rect.x + 58, rect.y + 88, rect.width - 90, 24), "Bosses defeated: " + selected.bossesDefeated, bodyStyle);
                    GUI.Label(new Rect(rect.x + 58, rect.y + 119, rect.width - 84, 52), "Visit Hollowglen, meet its traders, then explore the marked blight dens and the gate beyond them.", smallStyle);
                }
                GUI.Label(new Rect(rect.x + 18, rect.y + rect.height - 27, rect.width - 36, 18), SaveData.Root.worlds.Count + (SaveData.Root.worlds.Count == 1 ? " world saved" : " worlds saved"), smallStyle);
            }
        }

        private void DrawCreateCard(Rect rect, bool characterCard)
        {
            DrawCard(rect, new Color(0.125f, 0.17f, 0.15f));
            GUI.Label(new Rect(rect.x + 16, rect.y + 11, rect.width - 32, 20), characterCard ? "CREATE A CHARACTER" : "CREATE A WORLD", smallStyle);
            float inputWidth = Mathf.Max(80, rect.width - 124);
            Rect input = new Rect(rect.x + 15, rect.y + 39, inputWidth, 34);
            Rect action = new Rect(input.xMax + 8, rect.y + 39, rect.width - inputWidth - 38, 34);
            if (characterCard)
            {
                characterName = GUI.TextField(input, characterName, 24, textStyle);
                if (GUI.Button(action, "Create", buttonStyle))
                {
                    game.CreateCharacter(characterName);
                    selectedCharacterId = SaveData.Root.characters[SaveData.Root.characters.Count - 1].id;
                    characterName = "";
                    GUI.FocusControl(null);
                }
                GUI.Label(new Rect(rect.x + 16, rect.y + 79, rect.width - 32, 32), "Begins with a weak revolver and an empty bound grimoire.", smallStyle);
            }
            else
            {
                worldName = GUI.TextField(input, worldName, 30, textStyle);
                if (GUI.Button(action, "Create", buttonStyle))
                {
                    game.CreateWorld(worldName);
                    selectedWorldId = SaveData.Root.worlds[SaveData.Root.worlds.Count - 1].id;
                    worldName = "";
                    GUI.FocusControl(null);
                }
                GUI.Label(new Rect(rect.x + 16, rect.y + 79, rect.width - 32, 32), "Starts with a fresh village, gathering ground, and boss record.", smallStyle);
            }
        }

        private void MoveSelection(bool characters, int direction)
        {
            if (characters)
            {
                var list = SaveData.Root.characters;
                int index = list.FindIndex(c => c.id == selectedCharacterId);
                index = (index + direction + list.Count) % list.Count;
                selectedCharacterId = list[index].id;
            }
            else
            {
                var list = SaveData.Root.worlds;
                int index = list.FindIndex(w => w.id == selectedWorldId);
                index = (index + direction + list.Count) % list.Count;
                selectedWorldId = list[index].id;
            }
        }

        private void DrawGame()
        {
            const float headerHeight = 78f;
            DrawRect(new Rect(0, 0, Screen.width, headerHeight), new Color(Ink.r, Ink.g, Ink.b, 0.97f));
            DrawRect(new Rect(0, 0, Screen.width, 2), Gold);
            DrawRect(new Rect(0, headerHeight - 2, Screen.width, 2), new Color(Moss.r, Moss.g, Moss.b, 0.82f));

            ResourceInventory inventory = game.Character.inventory;
            int resourceSlots = Screen.width < 900 ? 3 : 5;
            float chipWidth = Screen.width < 900 ? 58f : Screen.width < 1200 ? 66f : 74f;
            float chipGap = 5f;
            float resourceStripWidth = resourceSlots * chipWidth + (resourceSlots - 1) * chipGap;
            float resourceX = Screen.width - 16f - resourceStripWidth;
            float worldWidth = Mathf.Clamp(Screen.width * 0.2f, 150f, 264f);
            float worldX = 16f;
            float healthX = worldX + worldWidth + 10f;
            float healthWidth = Mathf.Clamp(Screen.width * 0.18f, 168f, 238f);
            float statusX = healthX + healthWidth + 10f;
            float statusWidth = resourceX - statusX - 10f;

            Rect worldRect = new Rect(worldX, 8f, worldWidth, 62f);
            DrawCard(worldRect, Panel);
            GUI.Label(new Rect(worldRect.x + 12f, worldRect.y + 7f, worldRect.width - 24f, 22f), game.CurrentWorldName, headingStyle);
            GUI.Label(new Rect(worldRect.x + 13f, worldRect.y + 36f, worldRect.width - 26f, 18f),
                "LEVEL " + game.Character.level + "    ·    TIER " + (game.BossesDefeated + 1) + "    ·    " + game.BossesDefeated + " VICTORIES", smallStyle);

            Rect healthRect = new Rect(healthX, 8f, healthWidth, 62f);
            DrawCard(healthRect, Panel);
            GUI.Label(new Rect(healthRect.x + 12f, healthRect.y + 6f, healthRect.width - 24f, 18f), "VITALS", smallStyle);
            GUI.Label(new Rect(healthRect.x + 12f, healthRect.y + 6f, healthRect.width - 24f, 18f),
                Mathf.CeilToInt(game.PlayerHealth) + " / " + game.MaxHealthDisplay, rightSmallStyle);
            Color healthColor = Color.Lerp(new Color(0.78f, 0.33f, 0.28f), new Color(0.49f, 0.76f, 0.53f), game.HealthFraction);
            DrawRect(new Rect(healthRect.x + 10f, healthRect.y + 32f, healthRect.width - 20f, 17f), new Color(0.035f, 0.055f, 0.05f));
            DrawRect(new Rect(healthRect.x + 12f, healthRect.y + 34f, (healthRect.width - 24f) * Mathf.Clamp01(game.HealthFraction), 13f), healthColor);
            DrawRect(new Rect(healthRect.x + 10f, healthRect.y + 54f, healthRect.width - 20f, 3f), new Color(0.035f, 0.055f, 0.05f));
            DrawRect(new Rect(healthRect.x + 10f, healthRect.y + 54f, (healthRect.width - 20f) * game.ExperienceFraction, 3f), Gold);

            if (statusWidth >= 160f)
            {
                float loadoutWidth = Mathf.Min(220f, statusWidth);
                Rect loadoutRect = new Rect(statusX, 8f, loadoutWidth, 62f);
                DrawCard(loadoutRect, Panel);
                GUI.Label(new Rect(loadoutRect.x + 12f, loadoutRect.y + 6f, loadoutRect.width - 24f, 17f), "LOADOUT", smallStyle);
                GUI.Label(new Rect(loadoutRect.x + 12f, loadoutRect.y + 23f, loadoutRect.width - 24f, 20f), game.EquippedWeaponLabel, bodyStyle);
                GUI.Label(new Rect(loadoutRect.x + 12f, loadoutRect.y + 44f, loadoutRect.width - 24f, 14f),
                    "ARMOR  " + game.EquippedArmorProtection + "% guard", smallStyle);

                float spellCardX = loadoutRect.xMax + 8f;
                float spellCardWidth = Mathf.Min(210f, statusX + statusWidth - spellCardX);
                if (spellCardWidth >= 150f)
                {
                    Rect spellRect = new Rect(spellCardX, 8f, spellCardWidth, 62f);
                    DrawCard(spellRect, Panel);
                    GUI.Label(new Rect(spellRect.x + 12f, spellRect.y + 6f, spellRect.width - 24f, 17f), "ACTIVE SPELL", smallStyle);
                    GUI.Label(new Rect(spellRect.x + 12f, spellRect.y + 23f, spellRect.width - 24f, 20f), game.CurrentSpellLabel, bodyStyle);
                    GUI.Label(new Rect(spellRect.x + 12f, spellRect.y + 44f, spellRect.width - 24f, 14f),
                        game.SpellCount > 0 ? game.SpellCount + " PAGES  ·  Q TO CAST" : "LEARN AT A SPELLKEEPER", smallStyle);
                }
            }

            float chipX = resourceX;
            DrawHudResource(new Rect(chipX, 8f, chipWidth, 62f), 0, inventory.timber, "WOOD"); chipX += chipWidth + chipGap;
            DrawHudResource(new Rect(chipX, 8f, chipWidth, 62f), 1, inventory.stone, "STONE"); chipX += chipWidth + chipGap;
            DrawHudResource(new Rect(chipX, 8f, chipWidth, 62f), 2, inventory.iron, "IRON"); chipX += chipWidth + chipGap;
            if (resourceSlots > 3)
            {
                DrawHudResource(new Rect(chipX, 8f, chipWidth, 62f), 3, inventory.crystal, "CRYSTAL"); chipX += chipWidth + chipGap;
                DrawHudResource(new Rect(chipX, 8f, chipWidth, 62f), -1, game.Character.coins, "COINS");
            }

            if (boss != null && game.CurrentBoss != null)
            {
                float width = Mathf.Min(470, Screen.width - 48);
                Rect bar = new Rect((Screen.width - width) * 0.5f, 94, width, 30);
                DrawBar(bar, game.BossHealthFraction, new Color(0.78f, 0.34f, 0.31f),
                    game.CurrentBoss.DisplayName + "    " + Mathf.CeilToInt(game.CurrentBoss.health) + " / " + Mathf.CeilToInt(game.CurrentBoss.maxHealth));
            }

            if (GameplayInputAllowed && !game.BuildMode && game.CurrentBoss == null) DrawTrailQuickCard();
            if (GameplayInputAllowed && game.HasCombatTarget && !game.CombatTargetIsBoss)
            {
                Rect target = new Rect(Screen.width * 0.5f - 118f, Screen.height * 0.5f - 62f, 236f, 42f);
                DrawCard(target, new Color(0.045f, 0.07f, 0.063f, 0.88f));
                GUI.Label(new Rect(target.x + 10f, target.y + 3f, 154f, 17f), game.CombatTargetName, smallStyle);
                GUI.Label(new Rect(target.x + 158f, target.y + 3f, 68f, 17f), game.CombatTargetHealthText, rightSmallStyle);
                DrawRect(new Rect(target.x + 10f, target.y + 24f, target.width - 20f, 8f), new Color(0.015f, 0.025f, 0.022f));
                DrawRect(new Rect(target.x + 11f, target.y + 25f, (target.width - 22f) * game.CombatTargetHealthFraction, 6f), new Color(0.78f, 0.34f, 0.31f));
            }
            if (GameplayInputAllowed) DrawCrosshair();
            if (GameplayInputAllowed && !game.BuildMode && game.HuntStreak >= 2) DrawCombatStreak();
            string prompt = game.CurrentInteractionPrompt;
            if (!string.IsNullOrEmpty(prompt) && GameplayInputAllowed)
            {
                Rect promptRect = new Rect(Screen.width * 0.5f - 220f, Screen.height * 0.72f, 440f, 40f);
                DrawActionPrompt(promptRect, prompt);
            }
            if (game.BuildMode && GameplayInputAllowed)
            {
                float buildWidth = Mathf.Min(420f, Screen.width - 32f);
                Rect build = new Rect((Screen.width - buildWidth) * 0.5f, Screen.height * 0.60f, buildWidth, 32f);
                Color state = game.BuildPreviewValid ? Moss : new Color(0.78f, 0.37f, 0.31f);
                DrawCard(build, new Color(0.055f, 0.085f, 0.075f, 0.88f));
                DrawRect(new Rect(build.x, build.y, 3f, build.height), state);
                GUI.Label(new Rect(build.x + 7f, build.y + 1f, build.width - 14f, build.height - 2f), game.BuildPreviewReason, centeredStyle);
            }            if (!string.IsNullOrEmpty(game.NoticeText))
            {
                float width = Mathf.Min(570, Screen.width - 32);
                Rect notice = new Rect((Screen.width - width) * 0.5f, Screen.height - 142f, width, 38f);
                DrawCard(notice, new Color(0.055f, 0.085f, 0.075f, 0.96f));
                int iconA = game.NoticeResourceIconA;
                int iconB = game.NoticeResourceIconB;
                if (iconA >= 0 && resourceSprites != null && iconA < resourceSprites.Length)
                {
                    DrawRect(new Rect(notice.x, notice.y, 3f, notice.height), Moss);
                    if (resourceSprites[iconA] != null) GUI.DrawTexture(new Rect(notice.x + 10f, notice.y + 8f, 22f, 22f), resourceSprites[iconA].texture, ScaleMode.ScaleToFit, true);
                    float textOffset = 40f;
                    if (iconB >= 0 && iconB < resourceSprites.Length)
                    {
                        if (resourceSprites[iconB] != null) GUI.DrawTexture(new Rect(notice.x + 34f, notice.y + 8f, 22f, 22f), resourceSprites[iconB].texture, ScaleMode.ScaleToFit, true);
                        textOffset = 64f;
                    }
                    GUI.Label(new Rect(notice.x + textOffset, notice.y + 1f, notice.width - textOffset - 8f, notice.height - 2f), game.NoticeText, promptStyle);
                }
                else GUI.Label(notice, game.NoticeText, centeredStyle);
            }

            if (GameplayInputAllowed && !game.BuildMode)
            {
                DrawSpellHotbar();
                DrawTonicQuickSlot();
            }
            float controlsWidth = Mathf.Min(Screen.width - 32f, 1240f);
            Rect controlsRect = new Rect((Screen.width - controlsWidth) * 0.5f, Screen.height - 28f, controlsWidth, 22f);
            DrawCard(controlsRect, new Color(Ink.r, Ink.g, Ink.b, 0.9f));
            string controls = game.BuildMode
                ? "T  GRID SNAP " + (game.BuildSnapEnabled ? "ON" : "OFF") + "     ·     R  ROTATE     ·     LEFT CLICK  PLACE     ·     B  EXIT BUILD"
                : Screen.width < 900
                    ? "WASD MOVE · SHIFT RUN · ALT DODGE · CLICK ATTACK · Q SPELL · E USE · I PACK · F1 HELP"
                    : "WASD MOVE · SHIFT SPRINT · ALT DODGE · LEFT CLICK ATTACK · Q / RIGHT CLICK SPELL · F GATHER · E INTERACT · I PACK · J JOURNAL · C CRAFT · M MAP · F1 HELP";
            GUI.Label(controlsRect, controls, smallCenteredStyle);
            DrawMinimap();
            if (game.IsHurt) DrawRect(new Rect(0, 0, Screen.width, Screen.height), new Color(0.76f, 0.15f, 0.11f, 0.14f));
            if (GameplayInputAllowed && game.DamageDirectionFraction > 0f) DrawDamageDirectionIndicator();
            if (game.Player != null && game.Player.IsInvulnerable)
            {
                Color dodgeGlow = new Color(0.42f, 0.96f, 0.83f, 0.78f);
                DrawRect(new Rect(0, 0, Screen.width, 3f), dodgeGlow);
                DrawRect(new Rect(0, Screen.height - 3f, Screen.width, 3f), dodgeGlow);
                DrawRect(new Rect(0, 0, 3f, Screen.height), dodgeGlow);
                DrawRect(new Rect(Screen.width - 3f, 0, 3f, Screen.height), dodgeGlow);
            }
            if (!string.IsNullOrEmpty(panel)) DrawPanel();
        }

        private void DrawHudResource(Rect rect, int icon, int amount, string label)
        {
            DrawCard(rect, Card);
            if (icon >= 0 && resourceSprites != null && icon < resourceSprites.Length && resourceSprites[icon] != null)
                GUI.DrawTexture(new Rect(rect.x + (rect.width - 20f) * 0.5f, rect.y + 7f, 20f, 20f), resourceSprites[icon].texture, ScaleMode.ScaleToFit, true);
            else
            {
                Vector2 coin = new Vector2(rect.x + rect.width * 0.5f, rect.y + 17f);
                DrawDisc(coin, 8f, Gold);
                DrawDisc(coin, 5f, new Color(0.45f, 0.28f, 0.1f));
            }
            GUI.Label(new Rect(rect.x + 2f, rect.y + 27f, rect.width - 4f, 19f), amount.ToString(), bodyStyle);
            GUI.Label(new Rect(rect.x + 2f, rect.y + 45f, rect.width - 4f, 14f), label, smallCenteredStyle);
        }

        private void DrawTrailQuickCard()
        {
            GetCurrentTrail(out string objective, out string detail, out string action, out string target);
            float width = Mathf.Min(330f, Screen.width - 32f);
            Rect card = new Rect(16f, 86f, width, 40f);
            DrawCard(card, new Color(0.045f, 0.07f, 0.063f, 0.91f));
            DrawRect(new Rect(card.x, card.y, 3f, card.height), Moss);
            GUI.Label(new Rect(card.x + 10f, card.y + 2f, 42f, 16f), "TRAIL", smallStyle);
            Rect journalKey = new Rect(card.x + 10f, card.y + 19f, 20f, 16f);
            DrawRect(journalKey, Gold);
            GUI.Label(journalKey, "J", keyCapStyle);
            GUI.Label(new Rect(card.x + 56f, card.y + 3f, card.width - 66f, card.height - 6f), objective, bodyStyle);
        }

        private void DrawTonicQuickSlot()
        {
            if (game.Character == null) return;
            int tonics = game.Character.inventory.tonics;
            Rect slot = new Rect(16f, Screen.height - 83f, 146f, 50f);
            DrawCard(slot, new Color(0.07f, 0.11f, 0.095f, 0.96f));
            DrawRect(new Rect(slot.x, slot.y, 3f, slot.height), tonics > 0 ? new Color(0.73f, 0.53f, 0.87f) : new Color(Muted.r, Muted.g, Muted.b, 0.38f));
            Rect key = new Rect(slot.x + 8f, slot.y + 13f, 24f, 24f);
            DrawRect(key, Gold);
            GUI.Label(key, "H", keyCapStyle);
            Color bottle = tonics > 0 ? new Color(0.75f, 0.53f, 0.9f) : new Color(0.35f, 0.36f, 0.35f);
            DrawRect(new Rect(slot.x + 39f, slot.y + 8f, 12f, 6f), Color.Lerp(bottle, Color.white, 0.12f));
            DrawRect(new Rect(slot.x + 37f, slot.y + 14f, 16f, 23f), bottle);
            DrawRect(new Rect(slot.x + 39f, slot.y + 24f, 12f, 10f), Color.Lerp(bottle, new Color(0.96f, 0.75f, 0.46f), 0.36f));
            DrawRect(new Rect(slot.x + 40f, slot.y + 16f, 2f, 5f), new Color(1f, 1f, 1f, 0.68f));
            GUI.Label(new Rect(slot.x + 61f, slot.y + 5f, 77f, 18f), "FIELD TONIC", smallStyle);
            GUI.Label(new Rect(slot.x + 61f, slot.y + 23f, 77f, 20f), tonics > 0 ? "× " + tonics + " READY" : "NONE · BREW", smallStyle);
        }

        private void DrawSpellHotbar()
        {
            int slots = Mathf.Clamp(game.SpellCount, 1, 7);
            float gap = 6f;
            float slotWidth = Mathf.Min(82f, (Screen.width - 32f - gap * (slots - 1)) / slots);
            float height = 50f;
            float total = slots * slotWidth + (slots - 1) * gap;
            float x = (Screen.width - total) * 0.5f;
            float y = Screen.height - height - 35f;
            for (int i = 0; i < slots; i++)
            {
                Rect slot = new Rect(x + i * (slotWidth + gap), y, slotWidth, height);
                bool learned = i < game.SpellCount;
                bool active = learned && game.IsSelectedSpell(i);
                DrawCard(slot, active ? new Color(0.22f, 0.31f, 0.25f, 0.98f) : new Color(0.07f, 0.11f, 0.095f, 0.96f));
                DrawRect(new Rect(slot.x, slot.y, slot.width, active ? 3f : 1f), active ? Gold : new Color(Moss.r, Moss.g, Moss.b, 0.5f));
                GUI.Label(new Rect(slot.x + 5f, slot.y + 3f, 20f, 16f), (i + 1).ToString(), smallStyle);
                if (learned)
                {
                    Color glow = SpellColor(i);
                    DrawDisc(new Vector2(slot.x + 17f, slot.y + 27f), 5f, glow);
                    string name = GameManager.SpellLabel(game.SpellAt(i));
                    if (name.Length > 9) name = name.Substring(0, 8) + "…";
                    GUI.Label(new Rect(slot.x + 27f, slot.y + 14f, slot.width - 30f, 30f), name, smallCenteredStyle);
                    if (GUI.Button(slot, GUIContent.none, GUIStyle.none)) game.SelectSpell(i);
                }
                else
                {
                    GUI.Label(new Rect(slot.x + 4f, slot.y + 16f, slot.width - 8f, 28f), "LEARN A SPELL", smallCenteredStyle);
                    if (GUI.Button(slot, GUIContent.none, GUIStyle.none)) TogglePanel("grimoire");
                }
            }
        }

        private Color SpellColor(int index)
        {
            switch (index % 5)
            {
                case 0: return new Color(1f, 0.49f, 0.25f);
                case 1: return new Color(0.42f, 0.72f, 1f);
                case 2: return new Color(0.68f, 0.92f, 0.43f);
                case 3: return new Color(0.8f, 0.58f, 1f);
                default: return new Color(1f, 0.79f, 0.38f);
            }
        }
        private void DrawActionPrompt(Rect rect, string prompt)
        {
            DrawCard(rect, new Color(0.055f, 0.085f, 0.075f, 0.96f));
            string key = string.Empty;
            string action = prompt;
            if (prompt.StartsWith("E   ")) { key = "E"; action = prompt.Substring(4); }
            else if (prompt.StartsWith("F   ")) { key = "F"; action = prompt.Substring(4); }
            if (string.IsNullOrEmpty(key))
            {
                GUI.Label(rect, action, centeredStyle);
                return;
            }
            Rect keyRect = new Rect(rect.x + 8f, rect.y + 6f, 30f, rect.height - 12f);
            DrawRect(keyRect, Gold);
            GUI.Label(keyRect, key, keyCapStyle);
            GUI.Label(new Rect(keyRect.xMax + 10f, rect.y + 1f, rect.width - 58f, rect.height - 2f), action, promptStyle);
        }

        private void DrawDamageDirectionIndicator()
        {
            float angle = game.DamageDirectionAngle;
            float radians = angle * Mathf.Deg2Rad;
            Vector2 direction = new Vector2(Mathf.Sin(radians), -Mathf.Cos(radians));
            Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            float topBoundary = 150f;
            float bottomBoundary = Mathf.Max(topBoundary + 70f, Screen.height - 170f);
            float horizontalDistance = Mathf.Abs(direction.x) < 0.001f ? float.MaxValue :
                (direction.x > 0 ? Screen.width - 30f - center.x : center.x - 30f) / Mathf.Abs(direction.x);
            float verticalDistance = Mathf.Abs(direction.y) < 0.001f ? float.MaxValue :
                (direction.y > 0 ? bottomBoundary - center.y : center.y - topBoundary) / Mathf.Abs(direction.y);
            Vector2 point = center + direction * Mathf.Min(horizontalDistance, verticalDistance);
            Rect arrow = new Rect(point.x - 18f, point.y - 18f, 36f, 36f);
            Color previous = GUI.color;
            Matrix4x4 previousMatrix = GUI.matrix;
            float pulse = 0.76f + Mathf.Sin(Time.time * 17f) * 0.18f;
            GUI.color = new Color(1f, 0.32f, 0.22f, game.DamageDirectionFraction * pulse);
            GUIUtility.RotateAroundPivot(angle, arrow.center);
            GUI.Label(arrow, "▲", damageArrowStyle);
            GUI.matrix = previousMatrix;
            GUI.color = previous;
        }

        private void DrawCombatStreak()
        {
            int streak = game.HuntStreak;
            int bonus = Mathf.Clamp(streak - 1, 0, 5);
            float width = Mathf.Min(270f, Screen.width - 32f);
            Rect card = new Rect((Screen.width - width) * 0.5f, Screen.height * 0.5f + 20f, width, 32f);
            DrawCard(card, new Color(0.055f, 0.105f, 0.083f, 0.94f));
            GUI.Label(new Rect(card.x + 6f, card.y + 2f, card.width - 12f, 22f),
                "HUNT ×" + streak + "   ·   +" + bonus + " coins   ·   +" + (bonus * 2) + " XP", smallCenteredStyle);
            DrawRect(new Rect(card.x + 8f, card.yMax - 3f, card.width - 16f, 2f), new Color(0.02f, 0.035f, 0.03f));
            DrawRect(new Rect(card.x + 8f, card.yMax - 3f, (card.width - 16f) * game.HuntStreakFraction, 2f), Gold);
        }
        private void DrawCrosshair()
        {
            float x = Screen.width * 0.5f;
            float y = Screen.height * 0.5f;
            Color reticle = game.Player != null && game.Player.IsInvulnerable ? new Color(0.42f, 0.96f, 0.83f) : Gold;
            DrawRect(new Rect(x - 1, y - 8, 2, 5), reticle);
            DrawRect(new Rect(x - 1, y + 3, 2, 5), reticle);
            DrawRect(new Rect(x - 8, y - 1, 5, 2), reticle);
            DrawRect(new Rect(x + 3, y - 1, 5, 2), reticle);
            float hit = game.CombatHitFraction;
            if (hit > 0f)
            {
                Color confirm = game.CombatKillMarkerActive ? new Color(0.54f, 1f, 0.72f, Mathf.Clamp01(hit * 1.5f)) : new Color(1f, 0.93f, 0.72f, hit);
                float spread = 6f + (1f - hit) * 3f;
                DrawRotatedRect(new Rect(x - spread - 1f, y - spread - 3f, 2f, 6f), confirm, -45f);
                DrawRotatedRect(new Rect(x + spread - 1f, y - spread - 3f, 2f, 6f), confirm, 45f);
                DrawRotatedRect(new Rect(x - spread - 1f, y + spread - 3f, 2f, 6f), confirm, 45f);
                DrawRotatedRect(new Rect(x + spread - 1f, y + spread - 3f, 2f, 6f), confirm, -45f);
            }
        }

        private void DrawRotatedRect(Rect rect, Color color, float angle)
        {
            Matrix4x4 previous = GUI.matrix;
            GUIUtility.RotateAroundPivot(angle, rect.center);
            DrawRect(rect, color);
            GUI.matrix = previous;
        }

        private void DrawPanel()
        {
            DrawRect(new Rect(0, 0, Screen.width, Screen.height), new Color(0.015f, 0.025f, 0.021f, 0.66f));
            float width = Mathf.Min(panel == "vendor" ? 610 : panel == "map" ? 840 : panel == "journal" ? 680 : panel == "help" ? 650 : 570, Screen.width - 30);
            float height = Mathf.Min(Screen.height - 50, panel == "pause" ? 480 : 720);
            Rect rect = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
            DrawCard(rect, Panel);
            DrawRect(new Rect(rect.x, rect.y, rect.width, 4), panel == "vendor" ? Gold : Moss);
            DrawRect(new Rect(rect.x + 20, rect.y + 65, rect.width - 40, 1), new Color(Moss.r, Moss.g, Moss.b, 0.45f));
            GUI.Label(new Rect(rect.x + 22, rect.y + 17, width - 80, 33), PanelTitle(), headingStyle);
            if (GUI.Button(new Rect(rect.x + width - 54, rect.y + 14, 34, 32), "×", buttonStyle))
            {
                SaveSettingsIfDirty();
                if (panel == "vendor") game.CloseVendor();
                panel = "";
                SetCursorMode();
                return;
            }
            if (panel == "pause") { DrawPauseContents(rect); return; }
            if (panel == "map") { DrawMapPanel(rect); return; }
            Rect content = new Rect(rect.x + 22, rect.y + 80, width - 44, height - 102);
            GUILayout.BeginArea(content);
            panelScroll = GUILayout.BeginScrollView(panelScroll, false, true);
            GUILayout.BeginVertical();
            switch (panel)
            {
                case "help": DrawHelpPanel(); break;
                case "inventory": DrawInventoryPanel(); break;
                case "craft": DrawCraftPanel(); break;
                case "skills": DrawSkillsPanel(); break;
                case "grimoire": DrawGrimoirePanel(); break;
                case "vendor": DrawVendorPanel(); break;
                case "journal": DrawJournalPanel(); break;
                case "settings": DrawSettingsPanel(); break;
                case "dev": DrawDeveloperPanel(); break;
            }
            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private string PanelTitle()
        {
            if (panel == "craft" && craftingAtStation) return GameManager.StationLabel(stationKind).ToUpperInvariant();
            switch (panel)
            {
                case "help": return "FIELD GUIDE";
                case "inventory": return "FIELD PACK";
                case "craft": return "CAMP CRAFTING";
                case "skills": return "SKILL TREE";
                case "grimoire": return "BOUND GRIMOIRE";
                case "map": return "WORLD MAP";
                case "journal": return "ADVENTURE JOURNAL";
                case "settings": return "VIEW & AIM SETTINGS";
                case "vendor": return "HOLLOWGLEN MARKET";
                case "dev": return "DEVELOPER TOOLS";
                default: return "PAUSED";
            }
        }

        private void DrawSettingsPanel()
        {
            GUILayout.Label("Tune the first-person camera for your screen and mouse. Settings are saved on this device.", bodyStyle);
            GUILayout.Space(18);
            GUILayout.BeginVertical(cardStyle);
            GUILayout.Label("MOUSE SENSITIVITY", headingStyle);
            GUILayout.Label("Lower values make aiming steadier; higher values turn faster.", smallStyle);
            GUILayout.BeginHorizontal();
            float nextSensitivity = GUILayout.HorizontalSlider(settingsSensitivity, 0.04f, 0.32f, GUILayout.ExpandWidth(true));
            GUILayout.Label(settingsSensitivity.ToString("0.00"), bodyStyle, GUILayout.Width(48));
            GUILayout.EndHorizontal();
            if (Mathf.Abs(nextSensitivity - settingsSensitivity) > 0.0005f)
            {
                settingsSensitivity = nextSensitivity;
                PlayerPrefs.SetFloat("MosslightFrontier.LookSensitivity", settingsSensitivity);
                settingsDirty = true;
                if (game.Player != null) game.Player.SetLookSensitivity(settingsSensitivity);
            }
            GUILayout.EndVertical();
            GUILayout.Space(10);
            GUILayout.BeginVertical(cardStyle);
            GUILayout.Label("FIELD OF VIEW", headingStyle);
            GUILayout.Label("Widen the view to see more of the world around you.", smallStyle);
            GUILayout.BeginHorizontal();
            float nextFov = GUILayout.HorizontalSlider(settingsFieldOfView, 60f, 100f, GUILayout.ExpandWidth(true));
            GUILayout.Label(Mathf.RoundToInt(settingsFieldOfView) + "°", bodyStyle, GUILayout.Width(48));
            GUILayout.EndHorizontal();
            if (Mathf.Abs(nextFov - settingsFieldOfView) > 0.05f)
            {
                settingsFieldOfView = nextFov;
                PlayerPrefs.SetFloat("MosslightFrontier.CameraFov", settingsFieldOfView);
                settingsDirty = true;
                if (game.MainCamera != null) game.MainCamera.fieldOfView = settingsFieldOfView;
            }
            GUILayout.EndVertical();
            if (settingsDirty && Event.current.type == EventType.MouseUp && Event.current.button == 0) SaveSettingsIfDirty();
            GUILayout.Space(14);
            if (GUILayout.Button("Reset view settings", buttonStyle, GUILayout.Height(36)))
            {
                settingsSensitivity = 0.12f;
                settingsFieldOfView = 75f;
                PlayerPrefs.SetFloat("MosslightFrontier.LookSensitivity", settingsSensitivity);
                PlayerPrefs.SetFloat("MosslightFrontier.CameraFov", settingsFieldOfView);
                if (game.Player != null) game.Player.SetLookSensitivity(settingsSensitivity);
                if (game.MainCamera != null) game.MainCamera.fieldOfView = settingsFieldOfView;
                PlayerPrefs.Save();
                settingsDirty = false;
            }
            GUILayout.Space(10);
            if (GUILayout.Button("Return to pause menu", buttonStyle, GUILayout.Height(34)))
            {
                SaveSettingsIfDirty();
                panel = "pause";
                SetCursorMode();
            }
        }

        private void GetCurrentTrail(out string objective, out string detail, out string action, out string target)
        {
            CharacterData character = game.Character;
            ResourceInventory inventory = character.inventory;
             bool hasWorkbench = IsStationBuilt(StationKind.Workbench);
            bool hasForge = IsStationBuilt(StationKind.Forge);
            bool hasArcanum = IsStationBuilt(StationKind.Arcanum);
            if (!hasWorkbench)
            {
                objective = inventory.workbenchKits > 0 ? "Place your field workbench" : "Gather and craft your field workbench";
                detail = inventory.workbenchKits > 0 ? "Choose a clear, level patch near home, then use E to open its recipes." : "Collect 8 timber and 5 stone. Open crafting to make a workbench kit.";
                action = inventory.workbenchKits > 0 ? "PLACE WORKBENCH" : "OPEN CAMP CRAFTING";
                target = inventory.workbenchKits > 0 ? "build_workbench" : "craft";
            }
            else if (game.BossesDefeated == 0)
            {
                objective = "Find the Rift Gate";
                detail = "Open the map and track the gate. Boss victories earn skill points and add new pages to your bound grimoire.";
                action = "OPEN WORLD MAP";
                target = "map";
            }
            else if (character.gunTier == 0)
            {
                objective = "Train your revolver";
                detail = "Spend skill points and gathered metals to upgrade the permanent field revolver in the skill tree.";
                action = "OPEN SKILL TREE";
                target = "skills";
            }
            else if (!hasForge)
            {
                objective = "Build a village forge";
                detail = "Craft a forge kit at your workbench using 6 timber, 8 stone, and 4 iron.";
                action = "OPEN CAMP CRAFTING";
                target = inventory.forgeKits > 0 ? "build_forge" : "craft";
            }
            else if (!hasArcanum)
            {
                objective = "Build a runesmith altar";
                detail = "Craft the arcanum kit at a forge: 4 timber, 5 stone, 4 crystal, and 2 amber.";
                action = "OPEN CAMP CRAFTING";
                target = inventory.arcanumKits > 0 ? "build_arcanum" : "craft";
            }
            else
            {
                objective = "Scout beyond the village";
                detail = "Track new map markers, gather rare materials, and prepare for the next boss tier.";
                action = "OPEN WORLD MAP";
                target = "map";
            }
        }

        private void DrawJournalPanel()
        {
            CharacterData character = game.Character;
            bool hasWorkbench = IsStationBuilt(StationKind.Workbench);
            bool hasForge = IsStationBuilt(StationKind.Forge);
            bool hasArcanum = IsStationBuilt(StationKind.Arcanum);
            string objective, detail, action, target;
            GetCurrentTrail(out objective, out detail, out action, out target);
            GUILayout.Label("A few ideas for your next trip. The wilds are yours to explore in any order.", bodyStyle);
            GUILayout.Space(9);
            GUILayout.BeginVertical(cardStyle);
            GUILayout.Label("CURRENT TRAIL", smallStyle);
            GUILayout.Label(objective, headingStyle);
            GUILayout.Label(detail, bodyStyle);
            GUILayout.Space(8);
            if (GUILayout.Button(action, primaryStyle, GUILayout.Height(42))) FollowJournalStep(target);
            GUILayout.EndVertical();
            GUILayout.Space(11);
            GUILayout.Label("YOUR MILESTONES", smallStyle);
            DrawJournalMilestone("FIELD WORKBENCH", "Craft and place a station to unlock recipes.", hasWorkbench);
            DrawJournalMilestone("FIRST VICTORY", "Defeat the guardian at the Rift Gate.", game.BossesDefeated > 0);
            DrawJournalMilestone("GUN FRAME", "Upgrade the revolver from the skill tree.", character.gunTier > 0);
            DrawJournalMilestone("BOUND MAGIC", "Your grimoire contains " + game.SpellCount + " learned spell page(s).", game.SpellCount > 0);
            DrawJournalMilestone("FORGE & RUNESMITH", "Build advanced stations for stronger gear and magic.", hasForge && hasArcanum);
            GUILayout.Space(8);
            GUILayout.Label("J JOURNAL  ·  M MAP  ·  I PACK  ·  C CRAFT  ·  K SKILLS  ·  G GRIMOIRE", smallCenteredStyle);
        }

        private bool IsStationBuilt(StationKind kind)
        {
            if (game.World == null || game.World.buildings == null) return false;
            for (int i = 0; i < game.World.buildings.Count; i++)
            {
                BuildRecord record = game.World.buildings[i];
                if (record != null && record.kind == BuildKind.Station && record.stationKind == kind) return true;
            }
            return false;
        }

        private void FollowJournalStep(string target)
        {
            if (target == "build_workbench" || target == "build_forge" || target == "build_arcanum")
            {
                StationKind kind = target == "build_workbench" ? StationKind.Workbench : target == "build_forge" ? StationKind.Forge : StationKind.Arcanum;
                game.BeginStationBuild(kind);
                if (game.BuildMode) { panel = ""; SetCursorMode(); }
                return;
            }
            TogglePanel(target);
        }

        private void DrawJournalMilestone(string title, string detail, bool complete)
        {
            GUILayout.BeginHorizontal(cardStyle, GUILayout.MinHeight(58));
            Rect accent = GUILayoutUtility.GetRect(4f, 44f, GUILayout.Width(4f), GUILayout.Height(44f));
            DrawRect(accent, complete ? Moss : Gold);
            GUILayout.BeginVertical();
            GUILayout.Label(title + (complete ? "  ·  COMPLETE" : ""), headingStyle);
            GUILayout.Label(detail, smallStyle);
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            GUILayout.Space(6);
        }

        private void DrawDeveloperPanel()
        {
            GUILayout.Label("Quick world travel and movement controls for testing your current character.", bodyStyle);
            GUILayout.Space(16);
            string flight = game.DeveloperFlightActive ? "TURN FLIGHT OFF" : "TURN FLIGHT ON";
            if (GUILayout.Button(flight, game.DeveloperFlightActive ? buttonStyle : primaryStyle, GUILayout.Height(48)))
                game.ToggleDeveloperFlight();
            GUILayout.Space(8);
            GUILayout.Label(game.DeveloperFlightActive
                ? "Flight is active. Move with WASD, use Space to rise and Left Ctrl to descend."
                : "Flight is off. Turn it on to move freely through the world.", smallStyle);
            GUILayout.Space(16);
            if (GUILayout.Button("RETURN TO HOLLOWGLEN WAYSTONE", primaryStyle, GUILayout.Height(48)))
                game.TeleportHome();
            GUILayout.Space(10);
            GUILayout.Label("The developer menu stays available with F3. Returning home records the waystone as your save point.", smallStyle);
        }

        private void DrawPauseContents(Rect rect)
        {
            GUILayout.BeginArea(new Rect(rect.x + 26, rect.y + 88, rect.width - 52, rect.height - 110));
            GUILayout.Label("Take a breath. Your character, gathered supplies, and world progress save as you play.", bodyStyle);
            GUILayout.Space(22);
            if (GUILayout.Button("Return to the wilds", primaryStyle, GUILayout.Height(48)))
            {
                panel = "";
                SetCursorMode();
            }
            GUILayout.Space(10);
            if (GUILayout.Button("View and aim settings", buttonStyle, GUILayout.Height(40))) TogglePanel("settings");
            GUILayout.Space(8);
            if (GUILayout.Button("Save and return to character selection", buttonStyle, GUILayout.Height(44))) game.ReturnToMenu();
            GUILayout.Space(16);
            GUILayout.Label("WASD move  ·  Shift sprint  ·  Mouse look  ·  Left click attack  ·  Right click spell  ·  Space jump  ·  Left Alt dodge", smallStyle);
            GUILayout.Label("E interact  ·  F gather  ·  B build  ·  H tonic  ·  J journal  ·  1–7 spell pages", smallStyle);
            GUILayout.EndArea();
        }

        private void DrawHelpPanel()
        {
            GUILayout.Label("A quick field guide for the frontier. Press F1 again or Esc to return to play.", bodyStyle);
            GUILayout.Space(10);
            HelpCard("MOVE", "WASD move  ·  Mouse look  ·  Shift sprint  ·  Left Alt dodge  ·  Space jump");
            HelpCard("FIGHT", "Left click attack  ·  Q or right click cast  ·  1–7 select a spell  ·  H drink a tonic");
            HelpCard("EXPLORE", "F gather nearby resources  ·  E talk, loot, or use a station  ·  M view your map");
            HelpCard("BUILD", "B enter build mode  ·  T toggle grid snap  ·  R rotate  ·  Left click place");
            HelpCard("GROW STRONGER", "I or Tab pack  ·  C craft  ·  K skill tree  ·  G bound grimoire  ·  J journal");
            HelpCard("YOUR JOURNEY", "Boss dens appear on the map. Each victory raises the next challenge. Hollowglen is safe; its altar is your return point after defeat.");
        }

        private void HelpCard(string title, string detail)
        {
            GUILayout.BeginVertical(cardStyle);
            GUILayout.Label(title, headingStyle);
            GUILayout.Label(detail, bodyStyle);
            GUILayout.EndVertical();
            GUILayout.Space(7);
        }
        private void DrawInventoryPanel()
        {
            CharacterData character = game.Character;
            ResourceInventory inv = character.inventory;
            GUILayout.Label(character.name + "   ·   Level " + character.level, headingStyle);
            string experienceText = game.ExperienceForNextLevel == 0 ? "MAX LEVEL" : game.ExperienceInCurrentLevel + " / " + game.ExperienceForNextLevel + " XP TO NEXT LEVEL";
            GUILayout.Label(experienceText + "  ·  " + character.skillPoints + " skill points  ·  " + character.coins + " coins", smallStyle);
            GUILayout.Space(13);
            GUILayout.Label("GATHERED MATERIALS", smallStyle);
            GUILayout.Space(5);
            GUILayout.BeginHorizontal();
            DrawResourceCard(0, "Timber", inv.timber);
            DrawResourceCard(1, "Stone", inv.stone);
            DrawResourceCard(2, "Iron", inv.iron);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            DrawResourceCard(3, "Crystal", inv.crystal);
            DrawResourceCard(4, "Fiber", inv.fiber);
            DrawResourceCard(5, "Copper", inv.copper);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            DrawResourceCard(6, "Coal", inv.coal);
            DrawResourceCard(7, "Amber", inv.amber);
            DrawResourceCard(8, "Mooncap", inv.mooncap);
            GUILayout.EndHorizontal();
            GUILayout.Space(13);
            GUILayout.Label("PACKED ITEMS", smallStyle);
            GUILayout.BeginHorizontal();
            DrawItemCard("Field tonics", inv.tonics, new Color(0.65f, 0.43f, 0.68f));
            DrawItemCard("Stonewall kits", inv.wallKits, new Color(0.57f, 0.62f, 0.57f));
            DrawItemCard("Arcane wards", inv.wardKits, new Color(0.36f, 0.72f, 0.73f));
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            DrawItemCard("Workbench kits", inv.workbenchKits, new Color(0.58f, 0.4f, 0.24f));
            DrawItemCard("Forge kits", inv.forgeKits, new Color(0.52f, 0.55f, 0.55f));
            DrawItemCard("Arcanum kits", inv.arcanumKits, new Color(0.37f, 0.7f, 0.78f));
            GUILayout.EndHorizontal();
            GUILayout.Space(10);
            GUILayout.Label("EQUIPMENT", smallStyle);
            GUILayout.BeginVertical(cardStyle);
            GUILayout.Label("WEAPON SLOT   ·   " + game.EquippedWeaponLabel, headingStyle);
            GUILayout.Label(character.equippedWeapon == "pistol" ? "Permanent field gun · " + game.DamagePerShot + " damage" : character.equippedWeapon == "hunter_bow" ? "Ranged bow · " + (18 + character.gunPower * 4) + " damage" : string.IsNullOrEmpty(character.equippedWeapon) ? "No weapon equipped" : "Melee weapon · strike with left click", smallStyle);
            if (!string.IsNullOrEmpty(character.equippedWeapon) && GUILayout.Button("Unequip weapon", buttonStyle, GUILayout.Height(32))) game.EquipWeapon(string.Empty);
            for (int i = 0; i < character.ownedWeapons.Count; i++)
            {
                string weapon = character.ownedWeapons[i];
                if (weapon == character.equippedWeapon) continue;
                if (GUILayout.Button("Equip  ·  " + GameManager.WeaponLabel(weapon, character.gunTier), buttonStyle, GUILayout.Height(32))) game.EquipWeapon(weapon);
            }
            GUILayout.Space(10);
            GUILayout.Label("ARMOR SLOT   ·   " + game.EquippedArmorLabel, headingStyle);
            GUILayout.BeginHorizontal();
            DrawArmorPreview(character.equippedArmor);
            GUILayout.BeginVertical();
            GUILayout.Label(game.EquippedArmorProtection + "% incoming damage reduction", smallStyle);
            GUILayout.Label(string.IsNullOrEmpty(character.equippedArmor) ? "Craft armor to fill this slot." : "Worn on every journey · saved with this character.", smallStyle);
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            if (!string.IsNullOrEmpty(character.equippedArmor) && GUILayout.Button("Unequip armor", buttonStyle, GUILayout.Height(32))) game.EquipArmor(string.Empty);
            for (int i = 0; i < character.ownedArmors.Count; i++)
            {
                string armor = character.ownedArmors[i];
                if (armor == character.equippedArmor) continue;
                if (GUILayout.Button("Equip  ·  " + GameManager.ArmorLabel(armor) + "  ·  " + GameManager.ArmorProtectionFor(armor) + "%", buttonStyle, GUILayout.Height(32))) game.EquipArmor(armor);
            }
            GUILayout.Space(8);
            GUILayout.Label("BOUND GRIMOIRE   ·   " + game.SpellCount + " learned spell page(s)", bodyStyle);
            GUILayout.EndVertical();
        }

        private void DrawArmorPreview(string armorId)
        {
            Rect box = GUILayoutUtility.GetRect(58, 58, GUILayout.Width(58), GUILayout.Height(58));
            DrawRect(box, new Color(0.075f, 0.105f, 0.093f, 1));
            if (string.IsNullOrEmpty(armorId))
            {
                DrawRect(new Rect(box.x + 23, box.y + 8, 12, 14), new Color(0.31f, 0.38f, 0.34f));
                DrawRect(new Rect(box.x + 16, box.y + 23, 26, 22), new Color(0.31f, 0.38f, 0.34f));
                return;
            }
            Color tint = armorId == "leather_armor" ? new Color(0.61f, 0.39f, 0.23f) : armorId == "iron_armor" ? new Color(0.57f, 0.67f, 0.68f) : new Color(0.37f, 0.72f, 0.81f);
            DrawRect(new Rect(box.x + 22, box.y + 7, 14, 12), Color.Lerp(tint, Color.white, 0.18f));
            DrawRect(new Rect(box.x + 17, box.y + 18, 24, 24), tint);
            DrawRect(new Rect(box.x + 10, box.y + 19, 8, 17), tint);
            DrawRect(new Rect(box.x + 40, box.y + 19, 8, 17), tint);
            DrawRect(new Rect(box.x + 20, box.y + 42, 7, 10), Color.Lerp(tint, Color.black, 0.2f));
            DrawRect(new Rect(box.x + 31, box.y + 42, 7, 10), Color.Lerp(tint, Color.black, 0.2f));
            DrawRect(new Rect(box.x + 27, box.y + 22, 5, 14), new Color(0.94f, 0.73f, 0.38f));
        }

        private void DrawResourceCard(int icon, string title, int amount)
        {
            GUILayout.BeginVertical(cardStyle, GUILayout.ExpandWidth(true), GUILayout.Height(74));
            GUILayout.BeginHorizontal();
            Rect iconRect = GUILayoutUtility.GetRect(42, 42, GUILayout.Width(42), GUILayout.Height(42));
            if (resourceSprites != null && icon >= 0 && icon < resourceSprites.Length && resourceSprites[icon] != null)
                GUI.DrawTexture(iconRect, resourceSprites[icon].texture, ScaleMode.ScaleToFit, true);
            GUILayout.BeginVertical();
            GUILayout.Label(title, smallStyle);
            GUILayout.Label(amount.ToString(), headingStyle);
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
            GUILayout.Space(5);
        }

        private void DrawItemCard(string title, int amount, Color tint)
        {
            GUILayout.BeginVertical(cardStyle, GUILayout.ExpandWidth(true), GUILayout.Height(54));
            GUILayout.BeginHorizontal();
            GUILayout.Space(3);
            DrawRect(GUILayoutUtility.GetRect(8, 34, GUILayout.Width(8), GUILayout.Height(34)), tint);
            GUILayout.Space(5);
            GUILayout.BeginVertical();
            GUILayout.Label(title, smallStyle);
            GUILayout.Label(amount.ToString(), bodyStyle);
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
            GUILayout.Space(5);
        }

        private Texture2D[] CreateResourceIcons()
        {
            Texture2D[] result = new Texture2D[9];
            Color clear = new Color(0, 0, 0, 0);
            for (int icon = 0; icon < result.Length; icon++)
            {
                Texture2D texture = new Texture2D(16, 16, TextureFormat.RGBA32, false);
                texture.filterMode = FilterMode.Point;
                texture.wrapMode = TextureWrapMode.Clamp;
                Color[] pixels = new Color[16 * 16];
                for (int p = 0; p < pixels.Length; p++) pixels[p] = clear;
                Color baseColor = icon == 0 ? new Color(0.57f, 0.31f, 0.17f) :
                    icon == 1 ? new Color(0.54f, 0.58f, 0.52f) :
                    icon == 2 ? new Color(0.72f, 0.59f, 0.36f) :
                    icon == 3 ? new Color(0.35f, 0.75f, 0.82f) :
                    icon == 4 ? new Color(0.43f, 0.71f, 0.39f) :
                    icon == 5 ? new Color(0.88f, 0.42f, 0.22f) :
                    icon == 6 ? new Color(0.12f, 0.16f, 0.17f) :
                    icon == 7 ? new Color(0.98f, 0.65f, 0.2f) : new Color(0.72f, 0.48f, 0.71f);
                if (icon == 0)
                {
                    FillIcon(pixels, 2, 4, 13, 11, baseColor);
                    FillIcon(pixels, 2, 7, 13, 8, new Color(0.75f, 0.48f, 0.27f));
                    FillIcon(pixels, 1, 4, 3, 11, new Color(0.84f, 0.63f, 0.38f));
                }
                else if (icon == 3 || icon == 7)
                {
                    for (int y = 3; y <= 13; y++)
                        for (int x = 3; x <= 12; x++)
                            if (x + y >= 8 && x + y <= 18 && x - y >= -8 && x - y <= 8)
                                pixels[y * 16 + x] = x < 7 ? Color.Lerp(baseColor, Color.white, 0.38f) : baseColor;
                    FillIcon(pixels, 7, 6, 8, 11, Color.Lerp(baseColor, new Color(0.14f, 0.33f, 0.39f), 0.3f));
                }
                else if (icon == 4)
                {
                    FillIcon(pixels, 7, 2, 8, 13, new Color(0.53f, 0.38f, 0.23f));
                    FillIcon(pixels, 4, 8, 7, 10, baseColor);
                    FillIcon(pixels, 8, 5, 11, 7, Color.Lerp(baseColor, Color.white, 0.25f));
                    FillIcon(pixels, 3, 11, 5, 13, Color.Lerp(baseColor, Color.white, 0.16f));
                }
                else if (icon == 8)
                {
                    FillIcon(pixels, 7, 3, 8, 8, new Color(0.83f, 0.8f, 0.61f));
                    FillIcon(pixels, 4, 8, 11, 10, baseColor);
                    FillIcon(pixels, 5, 10, 10, 12, Color.Lerp(baseColor, Color.white, 0.18f));
                    pixels[11 * 16 + 4] = baseColor;
                    pixels[11 * 16 + 11] = baseColor;
                }
                else
                {
                    FillIcon(pixels, 3, 4, 12, 10, baseColor);
                    FillIcon(pixels, 4, 3, 11, 4, Color.Lerp(baseColor, Color.black, 0.24f));
                    FillIcon(pixels, 4, 10, 8, 11, Color.Lerp(baseColor, Color.white, 0.24f));
                    pixels[8 * 16 + 5] = Color.Lerp(baseColor, Color.white, 0.38f);
                    pixels[6 * 16 + 10] = Color.Lerp(baseColor, Color.black, 0.28f);
                    if (icon == 5) FillIcon(pixels, 6, 7, 9, 8, Color.Lerp(baseColor, Color.white, 0.35f));
                    if (icon == 6) FillIcon(pixels, 6, 8, 10, 9, new Color(0.36f, 0.42f, 0.42f));
                }
                texture.SetPixels(pixels);
                texture.Apply(false, true);
                result[icon] = texture;
            }
            return result;
        }

        private void FillIcon(Color[] pixels, int x0, int y0, int x1, int y1, Color color)
        {
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++) pixels[y * 16 + x] = color;
        }

        private void OnDestroy()
        {
            if (resourceSprites != null)
                foreach (Sprite sprite in resourceSprites) if (sprite != null) Destroy(sprite);
            if (resourceIcons != null)
                foreach (Texture2D texture in resourceIcons) if (texture != null) Destroy(texture);
        }

        private string MissingMaterials(ResourceInventory cost)
        {
            ResourceInventory have = game.Character.inventory;
            string missing = string.Empty;
            AppendShortfall(ref missing, "timber", have.timber, cost.timber);
            AppendShortfall(ref missing, "stone", have.stone, cost.stone);
            AppendShortfall(ref missing, "iron", have.iron, cost.iron);
            AppendShortfall(ref missing, "crystal", have.crystal, cost.crystal);
            AppendShortfall(ref missing, "fiber", have.fiber, cost.fiber);
            AppendShortfall(ref missing, "copper", have.copper, cost.copper);
            AppendShortfall(ref missing, "coal", have.coal, cost.coal);
            AppendShortfall(ref missing, "amber", have.amber, cost.amber);
            AppendShortfall(ref missing, "mooncap", have.mooncap, cost.mooncap);
            return missing;
        }

        private void AppendShortfall(ref string missing, string resource, int have, int need)
        {
            int shortfall = Mathf.Max(0, need - have);
            if (shortfall == 0) return;
            if (missing.Length > 0) missing += " · ";
            missing += shortfall + " " + resource;
        }
        private void DrawCraftPanel()
        {
            ResourceInventory inv = game.Character.inventory;
            if (craftingAtStation)
            {
                GUILayout.Label("Choose a recipe. Your gathered materials stay in your pack until a craft succeeds.", bodyStyle);
                GUILayout.Space(10);
                if (stationKind == StationKind.Workbench)
                {
                    StationRecipe("Stonewall kit", "3 timber · 2 stone · 1 copper", "wall");
                    StationRecipe("Oakwood sword", "5 timber · 3 fiber", "wood_sword");
                    StationRecipe("Hunter bow", "5 timber · 4 fiber · 1 copper", "hunter_bow");
                    StationRecipe("Trail leather", "2 timber · 9 fiber", "leather_armor");
                }
                else if (stationKind == StationKind.Forge)
                {
                    StationRecipe("Iron longsword", "6 iron · 2 timber · 1 copper", "iron_sword");
                    StationRecipe("Rampart war axe", "8 iron · 3 timber · 2 coal", "war_axe");
                    StationRecipe("Rampart plate", "12 iron · 4 coal · 3 fiber", "iron_armor");
                }
                else
                {
                    StationRecipe("Arcane ward kit", "2 stone · 2 crystal · 1 amber", "ward");
                    StationRecipe("Field tonic", "2 fiber · 1 mooncap", "tonic");
                    StationRecipe("Starforged blade", "4 iron · 6 crystal · 2 amber", "starblade");
                    StationRecipe("Aetherweave", "5 crystal · 4 amber · 6 fiber", "aether_armor");
                }
                GUILayout.Space(10);
                if (GUILayout.Button("Close recipes", buttonStyle, GUILayout.Height(36)))
                {
                    panel = "";
                    craftingAtStation = false;
                    SetCursorMode();
                }
                return;
            }

            GUILayout.Label("Gather materials to build stations. Use E beside a station to open its recipes.", bodyStyle);
            GUILayout.Space(12);
            StationKitCard("FIELD WORKBENCH", "8 timber · 5 stone", StationKind.Workbench, inv.workbenchKits);
            StationKitCard("VILLAGE FORGE", "6 timber · 8 stone · 4 iron  ·  requires a nearby workbench", StationKind.Forge, inv.forgeKits);
            StationKitCard("RUNESMITH ALTAR", "4 timber · 5 stone · 4 crystal · 2 amber  ·  requires a nearby forge", StationKind.Arcanum, inv.arcanumKits);
            GUILayout.Space(8);
            GUILayout.Label("After placing a kit, stand close and press E. Build previews snap to the ground; use T to toggle the 1 m grid and R to rotate.", smallStyle);
        }

        private bool CanCraftStationKitNow(StationKind kind)
        {
            ResourceInventory cost = kind == StationKind.Workbench ?
                new ResourceInventory { timber = 8, stone = 5 } : kind == StationKind.Forge ?
                new ResourceInventory { timber = 6, stone = 8, iron = 4 } :
                new ResourceInventory { timber = 4, stone = 5, crystal = 4, amber = 2 };
            bool prerequisite = kind == StationKind.Workbench || kind == StationKind.Forge && game.HasNearbyStation(StationKind.Workbench) || kind == StationKind.Arcanum && game.HasNearbyStation(StationKind.Forge);
            return prerequisite && game.CanAfford(cost);
        }

        private void StationKitCard(string title, string cost, StationKind kind, int ready)
        {
            GUILayout.BeginVertical(cardStyle);
            GUILayout.Label(title, headingStyle);
            GUILayout.Label(cost, smallStyle);
            bool prerequisite = kind == StationKind.Workbench || kind == StationKind.Forge && game.HasNearbyStation(StationKind.Workbench) || kind == StationKind.Arcanum && game.HasNearbyStation(StationKind.Forge);
            bool canCraft = CanCraftStationKitNow(kind);
            GUI.enabled = canCraft;
            string craftLabel = canCraft ? "Craft kit" : !prerequisite ? "Build the previous station first" : "Need " + MissingMaterials(kind == StationKind.Workbench ? new ResourceInventory { timber = 8, stone = 5 } : kind == StationKind.Forge ? new ResourceInventory { timber = 6, stone = 8, iron = 4 } : new ResourceInventory { timber = 4, stone = 5, crystal = 4, amber = 2 });
            if (GUILayout.Button(craftLabel, canCraft ? primaryStyle : buttonStyle, GUILayout.Height(36)) && canCraft) game.CraftStationKit(kind);
            GUI.enabled = true;
            if (ready > 0 && GUILayout.Button("Place kit  ·  " + ready + " ready", primaryStyle, GUILayout.Height(36)))
            {
                game.BeginStationBuild(kind);
                if (game.BuildMode) { panel = ""; craftingAtStation = false; SetCursorMode(); }
            }
            GUILayout.EndVertical();
            GUILayout.Space(8);
        }
        private ResourceInventory GetRecipeCost(string recipe)
        {
            switch (recipe)
            {
                case "wall": return new ResourceInventory { timber = 3, stone = 2, copper = 1 };
                case "wood_sword": return new ResourceInventory { timber = 5, fiber = 3 };
                case "hunter_bow": return new ResourceInventory { timber = 5, fiber = 4, copper = 1 };
                case "leather_armor": return new ResourceInventory { timber = 2, fiber = 9 };
                case "iron_sword": return new ResourceInventory { iron = 6, timber = 2, copper = 1 };
                case "war_axe": return new ResourceInventory { iron = 8, timber = 3, coal = 2 };
                case "iron_armor": return new ResourceInventory { iron = 12, coal = 4, fiber = 3 };
                case "ward": return new ResourceInventory { stone = 2, crystal = 2, amber = 1 };
                case "tonic": return new ResourceInventory { fiber = 2, mooncap = 1 };
                case "starblade": return new ResourceInventory { iron = 4, crystal = 6, amber = 2 };
                case "aether_armor": return new ResourceInventory { crystal = 5, amber = 4, fiber = 6 };
                default: return new ResourceInventory();
            }
        }

        private bool IsRecipeAlreadyOwned(string recipe)
        {
            return recipe.EndsWith("_armor") ? game.Character.ownedArmors.Contains(recipe) : recipe != "wall" && recipe != "ward" && recipe != "tonic" && game.Character.ownedWeapons.Contains(recipe);
        }

        private void StationRecipe(string title, string cost, string recipe)
        {
            GUILayout.BeginVertical(cardStyle);
            GUILayout.Label(title, headingStyle);
            GUILayout.Label(cost, smallStyle);
            bool owned = IsRecipeAlreadyOwned(recipe);
            bool canCraft = !owned && game.CanAfford(GetRecipeCost(recipe));
            GUI.enabled = canCraft;
            string action = owned ? "Already crafted · in your pack" : canCraft ? "Craft " + title : "Need " + MissingMaterials(GetRecipeCost(recipe));
            if (GUILayout.Button(action, canCraft ? primaryStyle : buttonStyle, GUILayout.Height(36)) && canCraft)
            {
                if (recipe == "wall") game.CraftWall();
                else if (recipe == "ward") game.CraftWard();
                else if (recipe == "tonic") game.CraftTonic();
                else game.CraftEquipment(recipe);
            }
            GUI.enabled = true;
            GUILayout.EndVertical();
            GUILayout.Space(8);
        }

        private void BeginPlacement(BuildKind kind)
        {
            game.BeginBuild(kind);
            if (!game.BuildMode) return;
            panel = "";
            SetCursorMode();
        }

        private void DrawSkillsPanel()
        {
            CharacterData character = game.Character;
            ResourceInventory inv = character.inventory;
            GUILayout.Label("Boss victories award skill points. Evolve your permanent field gun, or build up its power, speed, and reach.", bodyStyle);
            GUILayout.Space(8);
            GUILayout.Label("AVAILABLE POINTS   " + character.skillPoints, headingStyle);
            GUILayout.Space(10);
            string nextGun = character.gunTier >= 2 ? "At its final frame" : character.gunTier == 0 ? "Next · Iron Repeater" : "Next · Suncoil Handcannon";
            SkillButton("FIREARM FRAME", GameManager.WeaponLabel("pistol", character.gunTier) + "  ·  rank " + character.gunTier + " / 2  ·  " + nextGun, "firearm", character.gunTier, 2, inv.iron, inv.crystal);
            SkillButton("POWER", "Rank " + character.gunPower + " / 5   ·   " + game.DamagePerShot + " damage per shot", "power", character.gunPower, 5, inv.iron, inv.crystal);
            SkillButton("QUICKDRAW", "Rank " + character.gunSpeed + " / 5   ·   shorter firing delay", "speed", character.gunSpeed, 5, inv.iron, inv.crystal);
            SkillButton("STEADY HAND", "Rank " + character.gunRange + " / 3   ·   longer effective range", "range", character.gunRange, 3, inv.iron, inv.crystal);
            SkillButton("VITALITY", "Rank " + character.maxHealthBonus + " / 4   ·   +15 maximum health", "health", character.maxHealthBonus, 4, inv.iron, inv.crystal);
            GUILayout.Space(8);
            GUILayout.Label("Materials   ·   " + inv.iron + " iron   ·   " + inv.crystal + " crystal   ·   " + inv.coal + " coal   ·   " + inv.copper + " copper", smallStyle);
        }

        private void SkillButton(string title, string detail, string id, int rank, int max, int iron, int crystal)
        {
            GUILayout.BeginVertical(cardStyle);
            GUILayout.Label(title, headingStyle);
            GUILayout.Label(detail, smallStyle);
            int pointCost = id == "firearm" ? (rank == 0 ? 2 : 3) : 1 + rank / 2;
            int ironCost = id == "firearm" ? (rank == 0 ? 6 : 10) : id == "power" ? 3 + rank * 2 : id == "speed" ? 2 + rank : id == "range" ? 2 + rank : 1 + rank;
            int crystalCost = id == "firearm" ? (rank == 0 ? 0 : 3) : (id == "range" || id == "health") ? Mathf.Max(0, rank - 1) : 0;
            int coalCost = id == "firearm" ? (rank == 0 ? 3 : 5) : id == "power" ? 1 + rank : 0;
            int copperCost = id == "firearm" ? (rank == 0 ? 4 : 6) : id == "speed" ? 1 + rank : 0;
            string action = rank >= max ? "Fully trained" : "Train   ·   " + pointCost + " point(s)   ·   " + ironCost + " iron" +
                (crystalCost > 0 ? " + " + crystalCost + " crystal" : "") + (coalCost > 0 ? " + " + coalCost + " coal" : "") + (copperCost > 0 ? " + " + copperCost + " copper" : "");
            bool canTrain = rank < max && game.Character.skillPoints >= pointCost && iron >= ironCost && crystal >= crystalCost &&
                game.Character.inventory.coal >= coalCost && game.Character.inventory.copper >= copperCost;
            GUI.enabled = canTrain;
            if (GUILayout.Button(action, canTrain ? primaryStyle : buttonStyle, GUILayout.Height(38)) && canTrain) game.Upgrade(id);
            GUI.enabled = true;
            GUILayout.EndVertical();
            GUILayout.Space(8);
        }

        private void DrawGrimoirePanel()
        {
            GUILayout.Label("A bound book that travels with you. Learn a page and it stays in this grimoire.", bodyStyle);
            GUILayout.Space(10);
            GUILayout.Label("ACTIVE PAGE   " + game.CurrentSpellLabel, headingStyle);
            if (game.SpellCount == 0)
            {
                GUILayout.Label("No spells learned yet. Find a spellkeeper or defeat a boss to write your first page.", bodyStyle);
                return;
            }
            for (int i = 0; i < game.SpellCount; i++)
            {
                string id = game.SpellAt(i);
                string title = (i + 1) + "   ·   " + GameManager.SpellLabel(id) + (game.IsSelectedSpell(i) ? "   ·   ACTIVE" : "");
                if (GUILayout.Button(title + "\n" + SpellDescription(id), game.IsSelectedSpell(i) ? primaryStyle : buttonStyle, GUILayout.Height(61))) game.SelectSpell(i);
                GUILayout.Space(6);
            }
            GUILayout.Label("Number keys choose pages. Right click or Q casts the active page.", smallStyle);
        }

        private string SpellDescription(string id)
        {
            switch (id)
            {
                case "Emberbolt": return "A quick fire lance that burns through a boss's guard.";
                case "Aegis": return "Restore health with a brief protective ward.";
                case "Stormcall": return "Call lightning onto the ground beneath your aim.";
                case "Froststep": return "Move quickly for a short time to reposition.";
                case "VerdantSnare": return "Raise a ring of living thorns that damages enemies around your aim.";
                case "EchoingArcs": return "Release three rune shards in a bright, piercing volley.";
                case "Cometfall": return "Call a blazing crystal down onto a wide area.";
                default: return "A page from your bound grimoire.";
            }
        }

        private void DrawVendorPanel()
        {
            GUILayout.Label(vendorName + "   ·   " + game.Character.coins + " coins", headingStyle);
            GUILayout.Label(VendorGreeting(), smallStyle);
            GUILayout.Space(12);
            if (vendorKind == NpcKind.Spellkeeper)
            {
                ShopOffer("Stormcall", "A lightning strike for your grimoire.", 16, "spell_stormcall", !game.Character.learnedSpells.Contains("Stormcall"));
                ShopOffer("Froststep", "A quick movement spell for dangerous fights.", 18, "spell_froststep", !game.Character.learnedSpells.Contains("Froststep"));
                ShopOffer("Verdant Snare", "A ring of animated roots that damages nearby enemies.", 20, "spell_verdant", !game.Character.learnedSpells.Contains("VerdantSnare"));
                ShopOffer("Echoing Arcs", "Three bright rune shots released in a rapid volley.", 22, "spell_echoing", !game.Character.learnedSpells.Contains("EchoingArcs"));
                ShopOffer("Cometfall", "A blazing falling star with a wide impact.", 25, "spell_cometfall", !game.Character.learnedSpells.Contains("Cometfall"));
            }
            else if (vendorKind == NpcKind.Apothecary)
            {
                ShopOffer("Field tonic", "One tonic · restores health during a fight.", 6, "tonic", true);
                ShopOffer("Crystal bundle", "Three crystals for crafting and upgrades.", 9, "crystal_bundle", true);
                ShopOffer("Fiber bundle", "Five fiber for tonics and camp supplies.", 5, "fiber_bundle", true);
                ShopOffer("Mooncap bundle", "Four mooncaps for brewing field tonics.", 5, "mooncap_bundle", true);
                ShopOffer("Amber bundle", "Two amber for a ward kit.", 11, "amber_bundle", true);
            }
            else if (vendorKind == NpcKind.Smith)
            {
                ShopOffer("Iron bundle", "Five iron for revolver training.", 8, "iron_bundle", true);
                ShopOffer("Copper bundle", "Four copper for wall kits and quickdraw training.", 8, "copper_bundle", true);
                ShopOffer("Coal bundle", "Four coal for revolver power training.", 6, "coal_bundle", true);
                ShopOffer("Arcane ward kit", "A ready to place ward structure.", 15, "ward_kit", true);
                ShopOffer("Timber bundle", "Five timber for building.", 5, "timber_bundle", true);
            }
            else
            {
                ShopOffer("Field tonic", "One tonic · restores health during a fight.", 6, "tonic", true);
                ShopOffer("Timber bundle", "Five timber for building.", 5, "timber_bundle", true);
                ShopOffer("Fiber bundle", "Five fiber for camp supplies.", 5, "fiber_bundle", true);
            }
            GUILayout.Space(8);
            if (GUILayout.Button("Leave the shop", buttonStyle, GUILayout.Height(36)))
            {
                panel = "";
                game.CloseVendor();
                SetCursorMode();
            }
        }

        private string VendorGreeting()
        {
            switch (vendorKind)
            {
                case NpcKind.Spellkeeper: return "Learn a new page. It will be added to your bound grimoire.";
                case NpcKind.Apothecary: return "Useful things for long walks and longer fights.";
                case NpcKind.Smith: return "Iron, timber, and a ward kit. Make it count.";
                default: return "Take what you need before you head back out.";
            }
        }

        private void ShopOffer(string title, string detail, int price, string offerId, bool available)
        {
            GUILayout.BeginVertical(cardStyle);
            GUILayout.Label(title, headingStyle);
            GUILayout.Label(detail, smallStyle);
            bool canAfford = game.Character.coins >= price;
            string action = !available ? "Already learned" : canAfford ? "Buy   ·   " + price + " coins" : "Need " + (price - game.Character.coins) + " more coins";
            GUI.enabled = available && canAfford;
            if (GUILayout.Button(action, GUI.enabled ? primaryStyle : buttonStyle, GUILayout.Height(34)) && GUI.enabled) game.BuyOffer(offerId);
            GUI.enabled = true;
            GUILayout.EndVertical();
            GUILayout.Space(7);
        }

        private void DrawBar(Rect rect, float value, Color fill, string text)
        {
            DrawRect(rect, new Color(0.055f, 0.075f, 0.065f, 0.96f));
            DrawRect(new Rect(rect.x + 2, rect.y + 2, (rect.width - 4) * Mathf.Clamp01(value), rect.height - 4), fill);
            GUI.Label(rect, text, centeredStyle);
        }

        private void DrawCard(Rect rect, Color color)
        {
            DrawRect(new Rect(rect.x + 2, rect.y + 3, rect.width, rect.height), new Color(0, 0, 0, 0.22f));
            DrawRect(rect, color);
            DrawRect(new Rect(rect.x, rect.y, rect.width, 1), new Color(1, 1, 1, 0.055f));
        }

        private void DrawRect(Rect rect, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, pixel);
            GUI.color = previous;
        }

        // ---- Map drawing -----------------------------------------------------------------------

        private static Vector2 MapToLocal(Vector2 world, Vector2 origin, Vector2 centre, float pixelsPerUnit)
        {
            return new Vector2(centre.x + (world.x - origin.x) * pixelsPerUnit, centre.y - (world.y - origin.y) * pixelsPerUnit);
        }

        private static Vector2 ClampToSquare(Vector2 point, Vector2 centre, float halfExtent)
        {
            Vector2 offset = point - centre;
            float scale = Mathf.Max(Mathf.Abs(offset.x), Mathf.Abs(offset.y)) / halfExtent;
            return scale > 1f ? centre + offset / scale : point;
        }

        private void DrawLine(Vector2 from, Vector2 to, Color color, float width)
        {
            Vector2 d = to - from;
            float length = d.magnitude;
            if (length < 1f) return;
            Matrix4x4 previous = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, from);
            DrawRect(new Rect(from.x, from.y - width * 0.5f, length, width), color);
            GUI.matrix = previous;
        }

        private void DrawDiamond(Vector2 centre, float size, Color color)
        {
            Matrix4x4 previous = GUI.matrix;
            GUIUtility.RotateAroundPivot(45f, centre);
            DrawRect(new Rect(centre.x - size * 0.5f, centre.y - size * 0.5f, size, size), color);
            GUI.matrix = previous;
        }

        private void DrawDisc(Vector2 centre, float radius, Color color)
        {
            if (radius < 1f) return;
            int bands = Mathf.Clamp(Mathf.RoundToInt(radius / 2f), 6, 40);
            float height = radius * 2f / bands;
            for (int i = 0; i < bands; i++)
            {
                float y = -radius + (i + 0.5f) * height;
                float half = Mathf.Sqrt(Mathf.Max(0f, radius * radius - y * y));
                DrawRect(new Rect(centre.x - half, centre.y + y - height * 0.5f, half * 2f, height), color);
            }
        }

        private void DrawOutline(Rect rect, Color color)
        {
            DrawRect(new Rect(rect.x, rect.y, rect.width, 1), color);
            DrawRect(new Rect(rect.x, rect.yMax - 1, rect.width, 1), color);
            DrawRect(new Rect(rect.x, rect.y, 1, rect.height), color);
            DrawRect(new Rect(rect.xMax - 1, rect.y, 1, rect.height), color);
        }

        private void DrawMarkerIcon(Vector2 p, MapMarkerKind kind, float size, bool tracked)
        {
            Color color = MapUtil.KindColor(kind);
            Color dark = new Color(0.04f, 0.06f, 0.05f, 0.95f);
            if (tracked) DrawDiamond(p, size + 9f, new Color(Gold.r, Gold.g, Gold.b, 0.9f));
            if (kind == MapMarkerKind.Gate || kind == MapMarkerKind.Camp)
            {
                DrawDiamond(p, size + 3f, dark);
                DrawDiamond(p, size, color);
            }
            else
            {
                DrawRect(new Rect(p.x - (size + 3f) * 0.5f, p.y - (size + 3f) * 0.5f, size + 3f, size + 3f), dark);
                DrawRect(new Rect(p.x - size * 0.5f, p.y - size * 0.5f, size, size), color);
            }
        }

        private static float MarkerSize(MapMarkerKind kind)
        {
            switch (kind)
            {
                case MapMarkerKind.Village: return 11f;
                case MapMarkerKind.Gate: return 10f;
                case MapMarkerKind.Station: return 7f;
                default: return 8f;
            }
        }

        private void DrawPlayerArrow(Vector2 centre, float yaw, float scale)
        {
            Matrix4x4 previous = GUI.matrix;
            GUIUtility.RotateAroundPivot(yaw, centre);
            DrawRect(new Rect(centre.x - 1.5f * scale, centre.y - 12f * scale, 3f * scale, 12f * scale), Gold);
            DrawDiamond(centre, 9f * scale, new Color(0.04f, 0.06f, 0.05f, 0.95f));
            DrawDiamond(centre, 6f * scale, Cream);
            GUI.matrix = previous;
        }

        private void DrawMinimap()
        {
            if (game.Player == null || game.World == null) return;
            float size = Mathf.Clamp(Screen.height * 0.21f, 118f, 184f);
            float bottomClearance = GameplayInputAllowed && !game.BuildMode ? 103f : 42f;
            Rect rect = new Rect(Screen.width - size - 16f, Screen.height - size - bottomClearance, size, size);
            Color backing = new Color(0.055f, 0.085f, 0.07f, 0.88f);
            DrawCard(rect, backing);

            Vector2 me = game.PlayerMapPosition;
            float pixelsPerUnit = size * 0.5f / MinimapRange;
            Vector2 centre = new Vector2(size * 0.5f, size * 0.5f);
            float edge = size * 0.5f - 7f;
            IReadOnlyList<MapMarker> markers = game.MapMarkers;
            MapMarker tracked = game.TrackedMarker;

            GUI.BeginGroup(rect);
            DrawDisc(MapToLocal(WorldGenerator.VillageCenter, me, centre, pixelsPerUnit), WorldGenerator.VillageSafeRadius * pixelsPerUnit, new Color(Gold.r, Gold.g, Gold.b, 0.13f));
            if (tracked != null)
            {
                Vector2 target = ClampToSquare(MapToLocal(tracked.position, me, centre, pixelsPerUnit), centre, edge);
                DrawLine(centre, target, new Color(Gold.r, Gold.g, Gold.b, 0.5f), 1.5f);
            }
            for (int i = 0; i < markers.Count; i++)
            {
                MapMarker marker = markers[i];
                Vector2 p = MapToLocal(marker.position, me, centre, pixelsPerUnit);
                Vector2 clamped = ClampToSquare(p, centre, edge);
                bool offscreen = (clamped - p).sqrMagnitude > 0.5f;
                bool isTracked = tracked != null && tracked.id == marker.id;
                if (offscreen && !isTracked && marker.kind != MapMarkerKind.Village) continue;
                DrawMarkerIcon(clamped, marker.kind, offscreen ? MarkerSize(marker.kind) - 2f : MarkerSize(marker.kind), isTracked);
            }
            DrawPlayerArrow(centre, game.PlayerYaw, 1f);
            GUI.Label(new Rect(centre.x - 3f, 1f, 16f, 16f), "N", smallStyle);
            GUI.EndGroup();
            DrawOutline(rect, new Color(Moss.r, Moss.g, Moss.b, 0.6f));

            float labelWidth = Mathf.Max(size, 270f);
            Rect labelRect = new Rect(Screen.width - labelWidth - 16f, rect.y - 24f, labelWidth, 21f);
            DrawCard(labelRect, backing);
            string text = tracked != null
                ? tracked.label.ToUpperInvariant() + "   \u00b7   " + Mathf.RoundToInt(Vector2.Distance(me, tracked.position)) + " m   \u00b7   " + MapUtil.Compass(me, tracked.position)
                : "M   OPEN MAP";
            GUI.Label(new Rect(labelRect.x + 8f, labelRect.y + 2f, labelRect.width - 12f, 18f), text, smallStyle);
        }

        private void DrawMapPanel(Rect card)
        {
            Rect content = new Rect(card.x + 22, card.y + 80, card.width - 44, card.height - 102);
            float mapSize = Mathf.Min(content.height, content.width * 0.62f);
            Rect mapRect = new Rect(content.x, content.y, mapSize, mapSize);
            Rect listRect = new Rect(mapRect.xMax + 16f, content.y, content.width - mapSize - 16f, content.height);
            Vector2 me = game.PlayerMapPosition;
            IReadOnlyList<MapMarker> markers = game.MapMarkers;
            MapMarker tracked = game.TrackedMarker;

            Event current = Event.current;
            if (current.type == EventType.ScrollWheel && mapRect.Contains(current.mousePosition))
            {
                mapHalfRange = Mathf.Clamp(mapHalfRange * (current.delta.y > 0f ? 1.18f : 0.85f), 30f, 700f);
                current.Use();
            }

            DrawCard(mapRect, new Color(0.055f, 0.085f, 0.07f, 1f));
            float pixelsPerUnit = mapSize * 0.5f / mapHalfRange;
            Vector2 centre = new Vector2(mapSize * 0.5f, mapSize * 0.5f);
            float edge = mapSize * 0.5f - 6f;
            float step = mapHalfRange > 260f ? 100f : mapHalfRange > 90f ? 50f : 20f;

            GUI.BeginGroup(mapRect);
            int firstX = Mathf.CeilToInt((me.x - mapHalfRange) / step);
            int lastX = Mathf.FloorToInt((me.x + mapHalfRange) / step);
            for (int i = firstX; i <= lastX; i++)
                DrawRect(new Rect(centre.x + (i * step - me.x) * pixelsPerUnit, 0, 1, mapSize), new Color(1, 1, 1, i == 0 ? 0.13f : 0.045f));
            int firstZ = Mathf.CeilToInt((me.y - mapHalfRange) / step);
            int lastZ = Mathf.FloorToInt((me.y + mapHalfRange) / step);
            for (int i = firstZ; i <= lastZ; i++)
                DrawRect(new Rect(0, centre.y - (i * step - me.y) * pixelsPerUnit, mapSize, 1), new Color(1, 1, 1, i == 0 ? 0.13f : 0.045f));

            DrawDisc(MapToLocal(WorldGenerator.VillageCenter, me, centre, pixelsPerUnit), WorldGenerator.VillageSafeRadius * pixelsPerUnit, new Color(Gold.r, Gold.g, Gold.b, 0.13f));
            if (tracked != null)
                DrawLine(centre, ClampToSquare(MapToLocal(tracked.position, me, centre, pixelsPerUnit), centre, edge), new Color(Gold.r, Gold.g, Gold.b, 0.6f), 2f);

            for (int i = 0; i < markers.Count; i++)
            {
                MapMarker marker = markers[i];
                Vector2 p = MapToLocal(marker.position, me, centre, pixelsPerUnit);
                if (p.x < -8f || p.x > mapSize + 8f || p.y < -8f || p.y > mapSize + 8f) continue;
                bool isTracked = tracked != null && tracked.id == marker.id;
                DrawMarkerIcon(p, marker.kind, MarkerSize(marker.kind) + 2f, isTracked);
                GUI.Label(new Rect(p.x + 10f, p.y - 8f, 170f, 18f), marker.label, smallStyle);
                if (GUI.Button(new Rect(p.x - 11f, p.y - 11f, 22f, 22f), GUIContent.none, GUIStyle.none)) game.ToggleTrackedMarker(marker);
            }

            DrawPlayerArrow(centre, game.PlayerYaw, 1.3f);
            GUI.Label(new Rect(centre.x - 4f, 3f, 18f, 18f), "N", headingStyle);
            GUI.Label(new Rect(8f, mapSize - 22f, mapSize - 16f, 18f), "Grid " + Mathf.RoundToInt(step) + " m   \u00b7   scroll or +/- to zoom", smallStyle);
            GUI.EndGroup();
            DrawOutline(mapRect, new Color(Moss.r, Moss.g, Moss.b, 0.6f));

            GUILayout.BeginArea(listRect);
            GUILayout.BeginHorizontal();
            GUILayout.Label("PLACES", headingStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("-", buttonStyle, GUILayout.Width(36), GUILayout.Height(30))) mapHalfRange = Mathf.Clamp(mapHalfRange * 1.35f, 30f, 700f);
            if (GUILayout.Button("+", buttonStyle, GUILayout.Width(36), GUILayout.Height(30))) mapHalfRange = Mathf.Clamp(mapHalfRange * 0.74f, 30f, 700f);
            GUILayout.EndHorizontal();
            GUILayout.Label("Click a place on the map, or press TRACK, to follow it on your minimap.", smallStyle);
            GUILayout.Space(6);
            mapListScroll = GUILayout.BeginScrollView(mapListScroll, false, true);
            List<MapMarker> sorted = new List<MapMarker>(markers);
            sorted.Sort((a, b) => Vector2.Distance(me, a.position).CompareTo(Vector2.Distance(me, b.position)));
            for (int i = 0; i < sorted.Count; i++)
            {
                MapMarker marker = sorted[i];
                bool isTracked = tracked != null && tracked.id == marker.id;
                GUILayout.BeginHorizontal();
                GUILayout.BeginVertical();
                GUILayout.Label("<color=#" + ColorUtility.ToHtmlStringRGB(MapUtil.KindColor(marker.kind)) + ">" + marker.label + "</color>", bodyStyle);
                GUILayout.Label(MapUtil.KindName(marker.kind) + "   \u00b7   " + Mathf.RoundToInt(Vector2.Distance(me, marker.position)) + " m   \u00b7   " + MapUtil.Compass(me, marker.position), smallStyle);
                GUILayout.EndVertical();
                if (GUILayout.Button(isTracked ? "TRACKING" : "TRACK", isTracked ? primaryStyle : buttonStyle, GUILayout.Width(88), GUILayout.Height(34)))
                    game.ToggleTrackedMarker(marker);
                GUILayout.EndHorizontal();
                GUILayout.Space(6);
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        public bool BlocksWorldInput(Vector2 screenPosition) => !GameplayInputAllowed;
    }
}
