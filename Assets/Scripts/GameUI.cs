using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MosslightFrontier
{
    public sealed class GameUI : MonoBehaviour
    {
        private static readonly Color Ink = new Color(0.055f, 0.078f, 0.073f);
        private static readonly Color Panel = new Color(0.105f, 0.145f, 0.125f);
        private static readonly Color Card = new Color(0.15f, 0.2f, 0.165f);
        private static readonly Color Moss = new Color(0.47f, 0.62f, 0.43f);
        private static readonly Color Gold = new Color(0.91f, 0.7f, 0.39f);
        private static readonly Color Cream = new Color(0.94f, 0.91f, 0.8f);
        private static readonly Color Muted = new Color(0.68f, 0.73f, 0.65f);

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
        private bool stylesReady;
        private int styledWidth;
        private BossActor boss;
        private string vendorName;
        private NpcKind vendorKind;
        private StationKind stationKind;
        private bool craftingAtStation;
        private float mapHalfRange = 110f;
        private Vector2 mapListScroll;
        private const float MinimapRange = 55f;

        public bool BossShown => boss != null;
        public bool GameplayInputAllowed => page == "game" && string.IsNullOrEmpty(panel);

        public void Initialize(GameManager owner)
        {
            game = owner;
            pixel = CreateTexture(Color.white);
            buttonTexture = CreateTexture(Card);
            buttonHoverTexture = CreateTexture(new Color(0.22f, 0.29f, 0.22f));
            primaryTexture = CreateTexture(new Color(0.47f, 0.62f, 0.43f));
            fieldTexture = CreateTexture(new Color(0.075f, 0.105f, 0.093f));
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
            if (kb.iKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame) TogglePanel("inventory");
            if (kb.cKey.wasPressedThisFrame) TogglePanel("craft");
            if (kb.kKey.wasPressedThisFrame) TogglePanel("skills");
            if (kb.gKey.wasPressedThisFrame) TogglePanel("grimoire");
            if (kb.mKey.wasPressedThisFrame) TogglePanel("map");
            if (kb.f3Key.wasPressedThisFrame) TogglePanel("dev");
        }

        private void TogglePanel(string key)
        {
            if (panel == "vendor") game.CloseVendor();
            panel = panel == key ? "" : key;
            craftingAtStation = false;
            panelScroll = Vector2.zero;
            SetCursorMode();
        }

        private void EnsureStyles()
        {
            if (stylesReady && Mathf.Abs(styledWidth - Screen.width) < 220) return;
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
            DrawRect(new Rect(0, 0, Screen.width, 78), new Color(Ink.r, Ink.g, Ink.b, 0.94f));
            DrawRect(new Rect(0, 77, Screen.width, 2), new Color(Moss.r, Moss.g, Moss.b, 0.9f));
            ResourceInventory inventory = game.Character.inventory;
            bool compact = Screen.width < 1120;
            if (compact)
            {
                GUI.Label(new Rect(16, 10, 220, 26), game.CurrentWorldName, headingStyle);
                GUI.Label(new Rect(18, 43, 210, 18), "TIER " + (game.BossesDefeated + 1) + "   ·   " + game.BossesDefeated + " defeated", smallStyle);
                DrawBar(new Rect(242, 17, 170, 22), game.HealthFraction, new Color(0.52f, 0.72f, 0.48f), "HEALTH " + Mathf.CeilToInt(game.PlayerHealth) + " / " + game.MaxHealthDisplay);
                GUI.Label(new Rect(18, 59, Screen.width - 36, 17), "WOOD " + inventory.timber + "  STONE " + inventory.stone + "  IRON " + inventory.iron + "  CRYSTAL " + inventory.crystal + "  FIBER " + inventory.fiber + "  COINS " + game.Character.coins, smallStyle);
            }
            else
            {
                GUI.Label(new Rect(22, 12, 330, 27), game.CurrentWorldName + "   ·   Hollowglen", headingStyle);
                GUI.Label(new Rect(22, 44, 330, 20), "TIER " + (game.BossesDefeated + 1) + "   /   " + game.BossesDefeated + " bosses defeated", smallStyle);
                DrawBar(new Rect(365, 18, 226, 21), game.HealthFraction, new Color(0.52f, 0.72f, 0.48f), "HEALTH   " + Mathf.CeilToInt(game.PlayerHealth) + " / " + game.MaxHealthDisplay);
                float helpWidth = Mathf.Min(470, Screen.width * 0.38f);
                float helpX = Screen.width - helpWidth - 18;
                float resourceWidth = Mathf.Max(100, helpX - 377);
                GUI.Label(new Rect(365, 43, resourceWidth, 19), "WOOD " + inventory.timber + "   STONE " + inventory.stone + "   IRON " + inventory.iron, smallStyle);
                GUI.Label(new Rect(365, 60, resourceWidth, 17), "CRYSTAL " + inventory.crystal + "   FIBER " + inventory.fiber + "   COINS " + game.Character.coins, smallStyle);
                GUI.Label(new Rect(helpX, 15, helpWidth, 22), "I PACK   ·   C CRAFT   ·   K SKILLS   ·   G GRIMOIRE   ·   M MAP", smallStyle);
                GUI.Label(new Rect(helpX, 42, helpWidth, 20), "F gather   ·   E talk   ·   B build   ·   Q spell", smallStyle);
                GUI.Label(new Rect(helpX, 60, helpWidth, 16), game.EquippedWeaponLabel + "   ·   " + game.EquippedArmorProtection + "% armor", smallStyle);
            }

            if (boss != null && game.CurrentBoss != null)
            {
                float width = Mathf.Min(470, Screen.width - 48);
                Rect bar = new Rect((Screen.width - width) * 0.5f, 96, width, 29);
                DrawBar(bar, game.BossHealthFraction, new Color(0.75f, 0.35f, 0.3f), game.CurrentBoss.DisplayName + "    " + Mathf.CeilToInt(game.CurrentBoss.health) + " / " + Mathf.CeilToInt(game.CurrentBoss.maxHealth));
            }
            if (GameplayInputAllowed) DrawCrosshair();

            string prompt = game.CurrentInteractionPrompt;
            if (!string.IsNullOrEmpty(prompt) && GameplayInputAllowed)
            {
                Rect promptRect = new Rect(Screen.width * 0.5f - 210, Screen.height * 0.73f, 420, 38);
                DrawCard(promptRect, new Color(0.07f, 0.11f, 0.09f, 0.9f));
                GUI.Label(promptRect, prompt, centeredStyle);
            }
            if (game.BuildMode && GameplayInputAllowed)
            {
                Rect build = new Rect(Screen.width * 0.5f - 220, Screen.height * 0.78f, 440, 30);
                string preview = game.BuildPreviewValid ? "READY TO PLACE" : "BLOCKED SPACE";
                GUI.Label(build, "BUILD  ·  " + preview + "   ·   T snap   ·   R rotate   ·   click place   ·   B cancel", centeredStyle);
            }
            if (!string.IsNullOrEmpty(game.NoticeText))
            {
                float width = Mathf.Min(570, Screen.width - 32);
                Rect notice = new Rect((Screen.width - width) * 0.5f, Screen.height - 86, width, 42);
                DrawCard(notice, new Color(0.07f, 0.11f, 0.09f, 0.94f));
                GUI.Label(notice, game.NoticeText, centeredStyle);
            }
            DrawRect(new Rect(0, Screen.height - 30, Screen.width, 30), new Color(Ink.r, Ink.g, Ink.b, 0.88f));
            string controls = game.BuildMode
                ? "WASD move   ·   T snap   ·   R rotate   ·   Left click place   ·   B cancel"
                : "WASD move   ·   Mouse look   ·   Left click attack   ·   Right click / Q spell   ·   Space jump   ·   F gather   ·   E interact   ·   B build   ·   H tonic   ·   M map";
            GUI.Label(new Rect(18, Screen.height - 27, Screen.width - 36, 23), controls, smallStyle);
            DrawMinimap();
            if (game.IsHurt) DrawRect(new Rect(0, 0, Screen.width, Screen.height), new Color(0.76f, 0.15f, 0.11f, 0.15f));
            if (!string.IsNullOrEmpty(panel)) DrawPanel();
        }

        private void DrawCrosshair()
        {
            float x = Screen.width * 0.5f;
            float y = Screen.height * 0.5f;
            DrawRect(new Rect(x - 1, y - 8, 2, 5), Gold);
            DrawRect(new Rect(x - 1, y + 3, 2, 5), Gold);
            DrawRect(new Rect(x - 8, y - 1, 5, 2), Gold);
            DrawRect(new Rect(x + 3, y - 1, 5, 2), Gold);
        }

        private void DrawPanel()
        {
            DrawRect(new Rect(0, 0, Screen.width, Screen.height), new Color(0.015f, 0.025f, 0.021f, 0.66f));
            float width = Mathf.Min(panel == "vendor" ? 610 : panel == "map" ? 840 : 570, Screen.width - 30);
            float height = Mathf.Min(Screen.height - 50, panel == "pause" ? 480 : 720);
            Rect rect = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
            DrawCard(rect, Panel);
            DrawRect(new Rect(rect.x, rect.y, rect.width, 4), panel == "vendor" ? Gold : Moss);
            DrawRect(new Rect(rect.x + 20, rect.y + 65, rect.width - 40, 1), new Color(Moss.r, Moss.g, Moss.b, 0.45f));
            GUI.Label(new Rect(rect.x + 22, rect.y + 17, width - 80, 33), PanelTitle(), headingStyle);
            if (GUI.Button(new Rect(rect.x + width - 54, rect.y + 14, 34, 32), "×", buttonStyle))
            {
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
                case "inventory": DrawInventoryPanel(); break;
                case "craft": DrawCraftPanel(); break;
                case "skills": DrawSkillsPanel(); break;
                case "grimoire": DrawGrimoirePanel(); break;
                case "vendor": DrawVendorPanel(); break;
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
                case "inventory": return "FIELD PACK";
                case "craft": return "CAMP CRAFTING";
                case "skills": return "SKILL TREE";
                case "grimoire": return "BOUND GRIMOIRE";
                case "map": return "WORLD MAP";
                case "vendor": return "HOLLOWGLEN MARKET";
                case "dev": return "DEVELOPER TOOLS";
                default: return "PAUSED";
            }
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
            GUILayout.Label("The developer menu stays available with F3. Returning home saves your current world position first.", smallStyle);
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
            if (GUILayout.Button("Save and return to character selection", buttonStyle, GUILayout.Height(44))) game.ReturnToMenu();
            GUILayout.Space(16);
            GUILayout.Label("WASD move  ·  Mouse look  ·  Left click attack  ·  Right click spell  ·  Space jump", smallStyle);
            GUILayout.Label("E interact  ·  F gather  ·  B build  ·  H tonic  ·  1–4 spell pages", smallStyle);
            GUILayout.EndArea();
        }

        private void DrawInventoryPanel()
        {
            CharacterData character = game.Character;
            ResourceInventory inv = character.inventory;
            GUILayout.Label(character.name + "   ·   Level " + character.level, headingStyle);
            GUILayout.Label("" + character.experience + " experience  ·  " + character.skillPoints + " skill points  ·  " + character.coins + " coins", smallStyle);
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
            DrawRect(new Rect(box.x + 27, box.y + 22, 5, 14), new Color(0.91f, 0.7f, 0.39f));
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

        private void StationKitCard(string title, string cost, StationKind kind, int ready)
        {
            GUILayout.BeginVertical(cardStyle);
            GUILayout.Label(title, headingStyle);
            GUILayout.Label(cost, smallStyle);
            if (GUILayout.Button("Craft kit", buttonStyle, GUILayout.Height(34))) game.CraftStationKit(kind);
            if (ready > 0 && GUILayout.Button("Place kit  ·  " + ready + " ready", primaryStyle, GUILayout.Height(36)))
            {
                game.BeginStationBuild(kind);
                if (game.BuildMode) { panel = ""; craftingAtStation = false; SetCursorMode(); }
            }
            GUILayout.EndVertical();
            GUILayout.Space(8);
        }

        private void StationRecipe(string title, string cost, string recipe)
        {
            GUILayout.BeginVertical(cardStyle);
            GUILayout.Label(title, headingStyle);
            GUILayout.Label(cost, smallStyle);
            if (GUILayout.Button("Craft " + title, buttonStyle, GUILayout.Height(35)))
            {
                if (recipe == "wall") game.CraftWall();
                else if (recipe == "ward") game.CraftWard();
                else if (recipe == "tonic") game.CraftTonic();
                else game.CraftEquipment(recipe);
            }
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
            string action = available ? "Buy   ·   " + price + " coins" : "Already learned";
            GUI.enabled = available && game.Character.coins >= price;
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
            Rect rect = new Rect(Screen.width - size - 16f, Screen.height - size - 42f, size, size);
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
