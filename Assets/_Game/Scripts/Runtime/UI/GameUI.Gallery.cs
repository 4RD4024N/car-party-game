#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CarParty.Core;
using CarParty.Dev;
using CarParty.Localization;
using CarParty.Modes.Hud;
using CarParty.Networking;
using CarParty.Players;
using CarParty.UI.Hud;
using UnityEngine;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    /// <summary>Editor only: shows one screen at a time for the UI gallery (Car Party → UI Gallery), built by the same code as in the
    /// game. Nothing here runs in play mode or in a build.</summary>
    public partial class GameUI
    {
        /// <summary>A screen of the gallery: its id (the same as in docs/UI_SCREENS.md), group, name and the states it can be seen in.</summary>
        public sealed class GalleryScreen
        {
            public readonly string Id, Group, Name;
            public readonly string[] Variants;

            public GalleryScreen(string id, string group, string name, params string[] variants)
            {
                Id = id;
                Group = group;
                Name = name;
                Variants = variants.Length > 0 ? variants : new[] { "Varsayılan" };
            }
        }

        public static readonly GalleryScreen[] GalleryScreens =
        {
            new("parts.colours", "Ortak parçalar", "Renkler"),
            new("parts.controls", "Ortak parçalar", "Düğmeler ve alanlar"),
            new("parts.text", "Ortak parçalar", "Yazı boyutları"),
            new("parts.icons", "Ortak parçalar", "HUD ikonları"),
            new("menu.title", "Menü", "Ana menü", "Garaj", "Düz menü (garaj açılamazsa)"),
            new("menu.online", "Menü", "Online oyna", "Oda kur", "Odalar", "Odalar (boş)", "Kodla katıl", "Yerel test"),
            new("menu.garage", "Menü", "Garaj ve modifiye", GalleryEditorNames()),
            new("menu.presets", "Menü", "Kayıtlı araba görünümleri", "Boş yer seçili", "Dolu yer seçili"),
            new("menu.settings", "Menü", "Ayarlar", "Takım dolabı", "Oyun", "Ses", "Görüntü", "Kontroller: kamera", "Kontroller: gamepad", "Kontroller: tuşlar", "Görüntü: gelişmiş"),
            new("menu.stats", "Menü", "İstatistikler"),
            new("menu.trophies", "Menü", "Kupa odası", "Raf", "Seçili kupa"),
            new("menu.quit", "Menü", "Çıkış onayı"),
            new("menu.opening", "Menü", "Açılış kartı"),
            new("menu.pause", "Menü", "Duraklatma", "Düğmeler", "Ayarlar", "Kontroller"),
            new("room.main", "Oda", "Oda", "Özet", "Modlar", "Kurallar", "Ayarlar", "Araban"),
            new("room.drive", "Oda", "Lobide sürerken"),
            new("room.chat", "Oda", "Sohbet"),
            new("match.loading", "Maç akışı", "Maç yükleme", "Yarış", "Sumo", "Gece avı", "Görselsiz harita"),
            new("match.card", "Maç akışı", "Mod kartı", "Yarış", "Drift", "Sumo", "Mutatörlü"),
            new("match.countdown", "Maç akışı", "Geri sayım", "3", "1", "Mutatörlü", "Başla"),
            new("match.roundend", "Maç akışı", "Tur sonu", "Kazanan", "Tur puanları", "Maç puanları"),
            new("match.vote", "Maç akışı", "Oylama", "Mod seçimi", "İntikam seçimi"),
            new("match.podium", "Maç akışı", "Podyum", "İsimler", "Sonuç tablosuyla"),
            new("match.results", "Maç akışı", "Maç sonucu", "Tablo", "XP ile"),
            new("hud.race", "HUD", "Yarış", "Sürüş", "Geçiş", "En iyi tur", "Pist rekoru"),
            new("hud.elimination", "HUD", "Eleme", "Sürüş", "Bomba yakında", "Lav arkada"),
            new("hud.team", "HUD", "Takım", "Sürüş", "Kralsın, rakip yakın"),
            new("hud.points", "HUD", "Puan"),
            new("hud.items", "HUD", "Savaş Yarışı", "Sürüş", "Füze uzakta", "Füze yakında, kalkan elde", "Lider füzesi", "Ateş altında", "Nitro yanıyor", "Nitro bekliyor",
                "EMP", "Ters yön", "Füze, ilk kez", "Eşya siliniyor", "EMP, tamir elde"),
            new("hud.signs", "HUD", "Dünyadaki işaretler", "Park ediyor", "Halka sende", "Halkada çekişme", "Bomba başkasında", "Fitil bitiyor", "Gürültü", "Göz doluyor",
                "Görüldü", "Işık sönüyor", "Çanta yükleniyor", "Curling hızı", "İzleme", "İzleme, bahis açık", "Drone"),
            new("hud.events", "HUD", "Olaylar ve akış"),
            new("hud.table", "HUD", "Skor tablosu (Tab)"),
            new("hud.world", "HUD", "Araba üstü isimler", "Rozetler", "Üst üste arabalar", "İfade ve hazır"),
            new("hud.link", "HUD", "Bağlantı uyarısı"),
            new("pad.emotes", "HUD", "İfade çarkı (gamepad)"),
        };

        UiGalleryStage galleryStage;
        string galleryId;
        int galleryVariant;
        VisualElement galleryPage;

        internal void GalleryBuild(VisualElement target, StyleSheet sheet)
        {
            root = target;
            styleSheet = sheet;
            root.styleSheets.Add(sheet);
            root.AddToClassList("cp-root");
            BuildHud();
            BuildTitle();
            BuildMainMenu();
            BuildRoom();
            BuildPause();
            BuildChat();
            BuildResults();
            BuildPad();
            foreach (var child in root.Children()) child.style.display = DisplayStyle.None;
            foreach (var child in hud.Children()) child.style.display = DisplayStyle.None;
        }

        internal void GalleryShow(UiGalleryStage stage, string id, int variant)
        {
            galleryStage = stage;
            galleryId = id;
            galleryVariant = variant;
            var gm = stage.Game;
            stage.UseRealModes();
            switch (id)
            {
                case "parts.colours": GalleryPage(GalleryColours); break;
                case "parts.controls": GalleryPage(GalleryControls); break;
                case "parts.text": GalleryPage(GalleryTexts); break;
                case "parts.icons": GalleryPage(GalleryIcons); break;

                case "menu.title":
                    if (variant == 0)
                    {
                        GalleryGarage(Page.Title);
                        break;
                    }
                    Show(titleScreen, true);
                    Show(titleError, false);
                    Show(titleRejoin, false);
                    Show(titleOnlineTag, false);
                    BuildTitlePlayer();
                    Show(titlePlayer, true);
                    break;
                case "menu.online":
                    tab = Tab.Create;
                    GalleryGarage(Page.Online);
                    GalleryTab(variant switch { 0 => Tab.Create, 1 or 2 => Tab.Browse, 3 => Tab.Code, _ => Tab.Local }, full: variant == 1);
                    break;
                case "menu.garage": GalleryEditor(variant); break;
                case "menu.presets":
                    // two saved ones to look at when the player has none (nothing is kept)
                    if (CarPresets.FirstEmpty() == 0)
                        for (int i = 0; i < 2; i++) CarPresets.Save(i, new CarPreset { model = i, color = 3 + i * 4, pearl = -1, rim = -1, hat = -1, horn = -1 });
                    GalleryEditor(System.Array.FindIndex(GalleryEditorParts, p => p.part == EditorPart.Saved));
                    PresetSlot(variant == 0 ? Mathf.Max(0, CarPresets.FirstEmpty()) : 1);
                    break;
                case "menu.settings":
                    settingsControls = variant is 5 or 6 ? variant - 4 : 0;
                    settingsAdvanced = variant == 7;
                    GalleryGarage(Page.Settings, variant switch { 7 => 2, > 4 => 3, _ => variant - 1 });
                    break;
                case "menu.stats":
                case "menu.trophies":
                    GalleryGarage(Page.Stats);
                    garage.ShowAllTrophies(true);
                    SkipSpotlight();
                    trophyFocus = id == "menu.stats" ? TrophyCount : variant == 1 ? 3 : -1;
                    rig.Cut(StatsShot);
                    break;
                case "menu.quit":
                    GalleryGarage(Page.Title);
                    GarageSelect(GarageSpot.Quit);
                    rig.Cut(ExitShot);
                    break;
                case "menu.opening": OpeningCard.Preview(stage.Game.gameObject, root); break;
                case "menu.pause":
                    pauseLeaveButton.text = Loc.T(stage.Session.IsHost ? "pause.end" : "pause.leave");
                    Show(pausePanel, true);
                    if (variant > 0) ShowPauseSettings(true, controls: variant == 2);
                    break;

                case "room.main":
                    view = View.Room;
                    menuOpen = true;
                    stage.Round(GameState.Lobby, 0f, stage.RealModes[0]);
                    roomDrawerOpen = variant > 0;
                    roomTab = variant switch { 2 => RoomTab.Rules, 3 => RoomTab.Settings, 4 => RoomTab.Garage, _ => RoomTab.Modes };
                    roomGarageOpen = roomDrawerOpen && roomTab == RoomTab.Garage;
                    RebuildRoomCar();
                    if (roomTab == RoomTab.Settings) BuildRoomSettings();
                    Show(roomPanel, true);
                    break;
                case "room.drive":
                    view = View.Room;
                    menuOpen = false;
                    stage.Round(GameState.Lobby, 0f, stage.RealModes[0]);
                    Show(roomHint, true);
                    break;
                case "room.chat":
                    view = View.Room;
                    menuOpen = false;
                    var all = NetworkPlayer.All;
                    RoomChat.Clear();
                    RoomChat.Add(all[0].DisplayName, all[0].TextColor, "Hazır mıyız?");
                    RoomChat.Add(all[2].DisplayName, all[2].TextColor, "Bir dakika, garajdan çıkıyorum. Jant seçemedim, hepsi birbirinden güzel.");
                    RoomChat.Add(all[1].DisplayName, all[1].TextColor, "Tamam");
                    chatDirty = true;
                    break;

                case "match.loading":
                    stage.Round(GameState.Loading, 0f, stage.RealMode(variant switch { 1 => "SumoMode", 2 => "NightHuntMode", 3 => "StuntRaceMode", _ => "RaceMode" }));
                    foreach (var child in loadingPanel.Children()) child.style.display = DisplayStyle.None;
                    Show(loadingPanel, true);
                    Show(matchLoading, true);
                    break;
                case "match.card":
                    // held 2.3 s in: everything has landed
                    stage.Mutator(variant == 3 ? RoundMutator.LowGravity : RoundMutator.None);
                    stage.Round(GameState.Countdown, gm.CountdownSeconds + 1.2f, stage.RealMode(variant switch { 1 => "DriftMode", 2 => "SumoMode", _ => "RaceMode" }));
                    Show(hud, true);
                    break;
                case "match.countdown":
                    GalleryHud(UiGalleryMode.Kind.Race, playing: false);
                    int number = variant == 1 ? 1 : 3;
                    Show(hudCenter, true);
                    Show(announce, false);
                    Show(subAnnounce, false);
                    Show(countdown, true);
                    SetText(countdown, variant == 3 ? Loc.T("hud.go") : number.ToString());
                    countdown.style.color = variant == 3 ? CountGo : number <= 1 ? CountHot : Color.white;
                    if (variant == 3) countdown.style.fontSize = 150f;
                    Show(twistBanner, variant == 2);
                    SetText(twistName, GameManager.MutatorTitle(RoundMutator.LowGravity));
                    SetText(twistHint, GameManager.MutatorHint(RoundMutator.LowGravity));
                    break;
                case "match.roundend":
                    // the show learns the scores and the tower as the round runs, then its end is held at one moment
                    Show(hud, true);
                    stage.HudMode.Look = UiGalleryMode.Kind.Race;
                    stage.Scores(before: true);
                    stage.Round(GameState.Countdown, 1f);
                    roundShow.Refresh(gm, true);
                    stage.Round(GameState.Playing, 60f);
                    roundShow.Refresh(gm, true);
                    stage.Scores(before: false);
                    stage.RoundWinner(NetworkPlayer.Local);
                    stage.Round(GameState.RoundEnd, 5f);
                    break;
                case "match.vote":
                    Show(hud, true);
                    stage.Round(GameState.RoundEnd, 4f, stage.RealModes[0]);
                    int Mode(string type) => Array.IndexOf(stage.RealModes.ToArray(), stage.RealMode(type));
                    stage.Vote(new RoundVote
                    {
                        Active = true, Round = 3, ModeA = Mode("RaceMode"), ModeB = Mode("SumoMode"), ModeC = Mode("DriftMode"), VotesA = 2, VotesB = 1,
                        TwistA = RoundMutator.LowGravity, TwistB = RoundMutator.Ice, TwistC = RoundMutator.Turbo,
                        Picker = (variant == 1 ? NetworkPlayer.Local : NetworkPlayer.All[2]).NetworkObjectId,
                    });
                    break;
                case "match.podium":
                    stage.Scores(before: false);
                    stage.Round(GameState.MatchEnd, 12f);
                    stage.MatchOver(withXp: false);
                    garageCam = stage.MakePodium();
                    Show(resultsPanel, variant == 1);
                    break;
                case "match.results":
                    stage.Round(GameState.MatchEnd, 12f);
                    stage.MatchOver(withXp: variant == 1);
                    Show(resultsPanel, true);
                    break;

                case "hud.race":
                    GalleryHud(UiGalleryMode.Kind.Race, now: variant switch
                    {
                        1 => UiGalleryMode.Moment.Passing, 2 => UiGalleryMode.Moment.BestLap, 3 => UiGalleryMode.Moment.TrackRecord, _ => default,
                    });
                    if (variant >= 2) lapTimes.ShowRecord(variant == 2 ? LapRecord.Own : LapRecord.Track, 61.08f, 0.42f);
                    break;
                case "hud.elimination": GalleryHud(UiGalleryMode.Kind.Elimination, now: variant switch { 1 => UiGalleryMode.Moment.Bomb, 2 => UiGalleryMode.Moment.Lava, _ => default }); break;
                case "hud.team": GalleryHud(UiGalleryMode.Kind.Team, now: variant == 1 ? UiGalleryMode.Moment.Rival : default); break;
                case "hud.points": GalleryHud(UiGalleryMode.Kind.Points); break;
                case "hud.items":
                    stage.HudMode.Now = variant switch
                    {
                        9 => UiGalleryMode.Moment.RocketFar,
                        10 => UiGalleryMode.Moment.Discard,
                        11 => UiGalleryMode.Moment.EmpRepair,
                        _ => (UiGalleryMode.Moment)variant,
                    };
                    GalleryHud(UiGalleryMode.Kind.Items);
                    break;
                case "hud.signs": GalleryHud(UiGalleryMode.Kind.Elimination, now: UiGalleryMode.Moment.Park + variant); break;
                case "hud.events": GalleryHud(UiGalleryMode.Kind.Race); break;
                case "hud.world":
                    GalleryHud(UiGalleryMode.Kind.Race);
                    galleryNames = new WorldLabels();
                    root.Insert(0, galleryNames);
                    break;
                case "hud.link":
                    GalleryHud(UiGalleryMode.Kind.Race);
                    Show(feed, true);
                    feed.Link.Preview(184, 6);
                    break;
                case "pad.emotes":
                    GalleryHud(UiGalleryMode.Kind.Race);
                    Show(emoteWheel, true);
                    emoteSlots[1].AddToClassList("emote-slot--picked");
                    break;
                case "hud.table":
                    GalleryHud(UiGalleryMode.Kind.Race);
                    Show(scoreTable, true);
                    hud.AddToClassList("hud--table");
                    break;
                default: throw new ArgumentException("No gallery screen " + id);
            }
            GalleryTick();
        }

        bool GalleryPodiumEye(Vector3 world, out Vector2 at)
        {
            var view = garageCam.WorldToViewportPoint(world);
            at = new Vector2(view.x, 1f - view.y) * root.layout.size;
            return view.z > 0.5f;
        }

        float galleryFeedAt;
        WorldLabels galleryNames;

        // the two cars of the still, and more names round them
        void GalleryNames()
        {
            var middle = root.layout.size * 0.5f;
            var players = NetworkPlayer.All;
            galleryNames.PreviewStart();
            void Name(int player, float x, float y, float distance, string badge = null, bool ready = false, int emote = -1) =>
                galleryNames.Preview(players[player % players.Count], middle + new Vector2(x, y), distance, badge, ready, emote);
            switch (galleryVariant)
            {
                case 1:
                    Name(0, 96f, -236f, 34f);
                    Name(2, 140f, -248f, 40f);
                    Name(3, 70f, -262f, 46f);
                    Name(4, -44f, -266f, 50f);
                    Name(5, -90f, -272f, 60f);
                    break;
                case 2:
                    Name(0, 96f, -236f, 34f, ready: true);
                    Name(4, -44f, -266f, 50f, emote: 0);
                    break;
                default:
                    Name(0, 96f, -236f, 30f, Modes.SumoMode.RedTeam);
                    Name(2, -300f, -150f, 14f, Modes.SumoMode.BlueTeam);
                    Name(4, -44f, -276f, 46f, Modes.BombMode.BadgeId);
                    Name(3, 420f, -120f, 14f, Modes.DerbyMode.HealthBadge + " %64");
                    break;
            }
            galleryNames.PreviewDone();
        }

        internal void GalleryTick()
        {
            if (galleryStage == null || root == null) return;
            if (root.layout.width > 0f) root.EnableInClassList("cp-narrow", root.layout.width < NarrowWidth);
            GalleryGarageTick();
            var gm = galleryStage.Game;
            var local = NetworkPlayer.Local;
            switch (galleryId)
            {
                case "room.drive":
                    RefreshRoom(galleryStage.Session, gm);
                    GalleryHudTick(gm, local);
                    break;
                case "room.main": RefreshRoom(galleryStage.Session, gm); break;
                case "room.chat":
                    chatOpenedFrame = Time.frameCount;
                    RefreshChat();
                    break;
                case "match.loading":
                    GalleryLoading(gm, galleryVariant, local);
                    break;
                case "match.card": modeCard.Refresh(gm, true); break;
                case "match.vote": votePanel.Refresh(gm, true); break;
                case "match.results": RefreshResults(gm); break;
                case "match.podium":
                    podiumNames.Refresh(true, galleryVariant == 0, GalleryPodiumEye);
                    if (galleryVariant == 1) RefreshResults(gm);
                    break;
                case "match.roundend":
                    roundShow.Refresh(gm, true);
                    UiGalleryStage.SetField(roundShow, "shownAt", UiClock.Now - (galleryVariant switch { 0 => 1.2f, 1 => 4.6f, _ => 8.8f }));
                    break;
            }
            if (galleryId.StartsWith("hud.") || galleryId is "match.countdown" or "pad.emotes") GalleryHudTick(gm, local);
            if (galleryId == "hud.world") GalleryNames();
            if (galleryId == "match.countdown") Show(hudCenter, true);
            if (galleryId == "hud.table") scoreTable.Refresh(gm, tower.Entries);
            if (galleryId != "hud.events") return;
            Show(hudCenter, true);
            Show(centerEvents, true);
            popups.Tick();
            centerEvents.Tick();
            feed.Tick();
            if (UiClock.Now < galleryFeedAt) return;
            galleryFeedAt = UiClock.Now + 1f;
            var players = NetworkPlayer.All;
            int turn = (int)UiClock.Now;
            feed.Push(HudEvent.Feed((HudIcon)(1 + turn % 40), players[turn % players.Count], players[(turn + 1) % players.Count]));
            popups.Push(new HudText(turn % 2 == 0 ? "hud.derby.dealt" : "hud.derby.taken", 24f), turn % 2 == 0 ? HudTone.Gain : HudTone.Loss);
            centerEvents.Push(turn % 4 < 2 ? new HudText("hud.race.finallap.big") : new HudText("hud.race.wrongway"),
                turn % 4 < 2 ? default : new HudText("hud.race.wrongway.sub"));
        }

        /// <summary>The wheel over the picture: scrolls the list under the point (in panel pixels).</summary>
        internal void GalleryScrollAt(Vector2 at, float delta)
        {
            for (var e = root?.panel?.Pick(at); e != null; e = e.parent)
                if (e is ScrollView view)
                {
                    view.scrollOffset += new Vector2(0f, delta);
                    return;
                }
        }

        void GalleryHud(UiGalleryMode.Kind kind, bool playing = true, UiGalleryMode.Moment now = UiGalleryMode.Moment.Driving)
        {
            galleryStage.HudMode.Look = kind;
            if (kind != UiGalleryMode.Kind.Items) galleryStage.HudMode.Now = now;
            // on the road, as the player sees it: a still of the game's own chase view
            root.style.backgroundImage = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(GalleryRoad);
            root.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            root.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
            galleryStage.Round(playing ? GameState.Playing : GameState.Countdown, playing ? 102f : 3f);
            Show(hud, true);
            foreach (var part in new VisualElement[] { tower, matchStrip, hudTop, hudTitle, header, hudBottom, slots, speedo, nitroBottle })
                Show(part, true);
            Show(tower.parent, true);
            Show(feed, galleryId == "hud.events");
            Show(hudCenter, galleryId == "hud.events");
            foreach (var part in new VisualElement[] { countdown, twistBanner, announce, subAnnounce, hudStatus, twistChip, personal, hint, muffleRow, boostText, turnBack })
                Show(part, false);
            // the other modes' pieces, put away as the game does it
            var local = NetworkPlayer.Local;
            raceHud.Refresh(null);
            combatHud.Refresh(null, local);
            pointsHud.Refresh(null);
            bombHud.Refresh(null, local);
            dynoHud.Refresh(null);
            mineRadar.Refresh(null, local);
            bustGauge.Refresh(null, local);
            miniMap.Refresh(null, local, null);
        }

        // the maps the pictures were tried on; the last has none and shows the mode's drawn scene
        static readonly string[] GalleryMaps = { "map.Map_Race_Valley", "map.Map_Sumo_Tower", "map.night.1", "map.stunt" };

        void GalleryLoading(GameManager gm, int variant, NetworkPlayer local)
        {
            stagePlayers.Clear();
            foreach (var p in NetworkPlayer.All)
                stagePlayers.Add(new Loading.LoadingStage.Player { name = p.DisplayName, color = p.Color, progress = p.LoadProgress(0), ready = p.Slot == 0, local = p == local });
            matchLoading.Refresh(gm.Mode, GalleryMaps[Mathf.Clamp(variant, 0, GalleryMaps.Length - 1)], 1, stagePlayers, false, variant == 1 ? 12f : -1f);
        }

        /// <summary>A still through the follow camera (9 m back, 4 m up) in Map_Combat_Gen_Meadow; editor only, not in the game.</summary>
        const string GalleryRoad = "Assets/_Game/Scripts/Editor/UiGallery/CombatRoad.jpg";
        // where the car is on that still, from the middle of the picture
        static readonly Vector2 GalleryCarAt = new(0f, 57f), GalleryCarHalf = new(92f, 94f);

        // the signs round the car, held at one moment
        void GalleryRing(NetworkPlayer local)
        {
            var now = galleryStage.HudMode.Now;
            var size = root.layout.size;
            Show(carRing, true);
            carRing.PlaceAt(size * 0.5f + GalleryCarAt, GalleryCarHalf);
            float turn = Mathf.Repeat(UiClock.Now, 10f);
            carRing.DriveNitro(now switch { UiGalleryMode.Moment.Burning => 0.62f, UiGalleryMode.Moment.Empty => 0f, _ => 1f }, now == UiGalleryMode.Moment.Burning,
                now == UiGalleryMode.Moment.Empty ? 10f - turn : 0f);
            threats.Clear();
            var threat = now switch
            {
                UiGalleryMode.Moment.RocketFar => (HudIcon.Rocket, HudThreatLook.Chasing, new Vector3(1.6f, 0f, -4f), 0.25f),
                UiGalleryMode.Moment.RocketNear => (HudIcon.Rocket, HudThreatLook.Chasing, new Vector3(-0.6f, 0f, -4f), 0.95f),
                UiGalleryMode.Moment.LeaderRocket => (HudIcon.Rocket, HudThreatLook.Leader, new Vector3(-3f, 0f, -3f), 0.6f),
                UiGalleryMode.Moment.Gunfire => (HudIcon.Gun, HudThreatLook.Hitting, new Vector3(3f, 0f, -1.5f), 0.5f),
                UiGalleryMode.Moment.Bomb => (HudIcon.Bomb, HudThreatLook.Chasing, new Vector3(4f, 0f, -1f), 0.7f),
                UiGalleryMode.Moment.Lava => (HudIcon.Boost, HudThreatLook.Chasing, new Vector3(0f, 0f, -1f), 0.6f),
                UiGalleryMode.Moment.Rival => (HudIcon.Car, HudThreatLook.Chasing, new Vector3(-4f, 0f, -2f), 0.7f),
                _ => default,
            };
            if (threat.Item1 != HudIcon.None)
                threats.Add(new HudThreat
                {
                    Icon = threat.Item1, Look = threat.Item2, Position = threat.Item3, Near = threat.Item4,
                    Beat = Mathf.Repeat(UiClock.Now / HudThreat.Interval(threat.Item4), 1f),
                });
            carRing.Threaten(threats, Vector3.forward, Vector3.zero, now switch
            {
                UiGalleryMode.Moment.Bomb => "hud.threat.bomb",
                UiGalleryMode.Moment.Rival => "hud.threat.rival",
                UiGalleryMode.Moment.RocketFar when galleryVariant == 9 => "hud.threat.rocket",
                _ => null,
            });
            bool emp = now == UiGalleryMode.Moment.Emp;
            Show(hudCenter, emp || now == UiGalleryMode.Moment.WrongWay);
            Show(centerEvents, false);
            combatHud.Refresh(emp ? 4f - Mathf.Repeat(UiClock.Now, 4f) : 0f);
            turnBack.Refresh(now == UiGalleryMode.Moment.WrongWay);
        }

        // the still's camera, near enough: 9 m behind the car, 4 m up, looking a little down
        bool GalleryEye(Vector3 world, out Vector2 at, out float metre)
        {
            const float Lens = 920f;
            var view = Quaternion.Inverse(Quaternion.Euler(16f, 0f, 0f)) * (world - new Vector3(0f, 4f, -9f));
            at = default;
            metre = 0f;
            if (view.z < 0.5f) return false;
            metre = Lens / view.z;
            at = root.layout.size * 0.5f + new Vector2(view.x, -view.y) * metre;
            return true;
        }

        // the signs of HudSign, the speed bar and the watching line, held at one moment
        void GallerySigns()
        {
            var now = galleryStage.HudMode.Now;
            float turn = Mathf.Repeat(UiClock.Now, 4f) / 4f;
            HudSign Own(HudIcon icon, HudSignLook look, float share, string words = null) => new() { Icon = icon, Look = look, Share = share, Own = true, Words = words };
            HudSign At(HudIcon icon, HudSignLook look, float share, Vector3 at, float around = 0f) => new() { Icon = icon, Look = look, Share = share, Position = at, Around = around };
            signData.Clear();
            var ring = new Vector3(3f, 4.5f, 16f);
            var carrier = new Vector3(-3.2f, 2.7f, 9f);
            switch (now)
            {
                case UiGalleryMode.Moment.Park: signData.Add(Own(HudIcon.Parking, HudSignLook.Work, turn, "hud.sign.park")); break;
                case UiGalleryMode.Moment.Hill: signData.Add(At(HudIcon.Crown, HudSignLook.Work, 0.35f + 0.4f * turn, ring)); break;
                case UiGalleryMode.Moment.HillContested: signData.Add(At(HudIcon.Crown, HudSignLook.Danger, 1f, ring)); break;
                case UiGalleryMode.Moment.Fuse: signData.Add(At(HudIcon.Bomb, HudSignLook.Fuse, 0.9f - 0.3f * turn, carrier, 1.1f)); break;
                case UiGalleryMode.Moment.FuseShort: signData.Add(At(HudIcon.Bomb, HudSignLook.Fuse, 0.24f - 0.2f * turn, new Vector3(0f, 2.7f, 0f), 1.1f)); break;
                case UiGalleryMode.Moment.EyeFilling: signData.Add(Own(HudIcon.Seen, HudSignLook.Seen, 0.2f + 0.75f * turn)); break;
                case UiGalleryMode.Moment.Noise: signData.Add(Own(HudIcon.Repair, HudSignLook.Work, 0.6f)); break;
                case UiGalleryMode.Moment.Seen: signData.Add(Own(HudIcon.Seen, HudSignLook.Seen, 1f)); break;
                case UiGalleryMode.Moment.LightOut: signData.Add(Own(HudIcon.Speed, HudSignLook.Danger, 1f - turn)); break;
                case UiGalleryMode.Moment.Bag: signData.Add(Own(HudIcon.Money, HudSignLook.Work, turn)); break;
            }
            Show(signs, true);
            signs.Hear(now == UiGalleryMode.Moment.Noise ? 0.9f : 0f, new Vector3(0f, 0.1f, 0f));
            signs.Refresh(signData, carRing.Side, GalleryEye, 1f);
            aimBar.Refresh(now == UiGalleryMode.Moment.Aim, new HudAim { Speed = 30f + 45f * turn, Low = 30f, High = 90f, From = 54.5f, To = 67.8f, Best = 61.4f });
            string who = Plainly(NetworkPlayer.All[2].DisplayName);
            string line = now switch
            {
                UiGalleryMode.Moment.Watch => HintText("ui.watch.player", ("player", who)),
                UiGalleryMode.Moment.WatchBet => HintText("ui.watch.player", ("player", who)) + Between + HintText("ui.watch.bet", ("o", Loc.Number(2.4f, 1)), ("s", 50), ("w", 70)),
                UiGalleryMode.Moment.Drone => HintText("ui.watch.drone.ready", ("a", who)),
                _ => null,
            };
            hint.EnableInClassList("hud-hint--watch", line != null);
            hint.Template = line ?? string.Empty;
            Show(hint, line != null);
        }

        void GalleryHudTick(GameManager gm, NetworkPlayer local)
        {
            bool playing = gm.State == GameState.Playing;
            SetPlain(gm.Mode.PlainHud);
            if (plainHud) GalleryRing(local);
            if (plainHud) GallerySigns();
            SetText(hudTitle, plainHud ? "1:42" : playing ? gm.Mode.DisplayName + "   1:42" : gm.Mode.DisplayName);
            Show(header, playing);
            header.Refresh(gm.Mode, 10f);
            tower.Refresh(gm);
            matchStrip.Refresh(gm);
            if (playing) personalPlate.Refresh(gm.Mode, local);
            else personalPlate.Hide();
            lapTimes.Refresh(playing ? gm.Mode : null, null, local);
            if (gm.Mode is UiGalleryMode { Now: UiGalleryMode.Moment.BestLap or UiGalleryMode.Moment.TrackRecord }) lapTimes.HoldRecord();
            slotData.Clear();
            if (playing) gm.Mode.FillHudSlots(local, slotData);
            slots.Refresh(slotData);
            SetText(speed, playing ? "148" : "0");
            gauge.Drive(playing ? 0.62f : 0f);
            var moment = galleryStage.HudMode.Now;
            if (plainHud) nitroBottle.Drive(moment switch { UiGalleryMode.Moment.Burning => 0.62f, UiGalleryMode.Moment.Empty => 0f, _ => 1f }, moment == UiGalleryMode.Moment.Burning, moment == UiGalleryMode.Moment.Empty);
            else nitroBottle.Drive(0.7f, false, false);
        }

        // the page's own messages come from a real session: none here
        void GalleryMenuNotes()
        {
            Show(errorBox, false);
            Show(steamText, false);
            Show(closeMenuButton, false);
        }

        // not SelectTab for the list: that asks Steam for its rooms
        void GalleryTab(Tab value, bool full)
        {
            tab = value;
            if (tab != Tab.Browse)
            {
                SelectTab(tab);
                return;
            }
            tabPage.Clear();
            for (int i = 0; i < pageTabs.Count; i++) pageTabs[i].EnableInClassList("tab--active", i == (int)tab);
            BuildBrowseTab();
            galleryStage.Rooms(full ? GalleryRooms() : Array.Empty<RoomInfo>());
            RefreshRoomList(galleryStage.Session);
        }

        static RoomInfo[] GalleryRooms() => new[]
        {
            new RoomInfo { Name = "Baran'ın odası", HostName = "Baran", Players = 3, MaxPlayers = 8 },
            new RoomInfo { Name = "Cuma akşamı parti, herkes gelsin", HostName = "Gümüşhaneli Şoför", Players = 6, MaxPlayers = 8, InGame = true },
            new RoomInfo { Name = "Dolu oda", HostName = "Vites", Players = 8, MaxPlayers = 8 },
        };

        // ---- the shared parts on one page ----

        void GalleryPage(Action<VisualElement> fill)
        {
            galleryPage = new VisualElement();
            galleryPage.style.position = Position.Absolute;
            galleryPage.style.left = galleryPage.style.right = 60f;
            galleryPage.style.top = galleryPage.style.bottom = 40f;
            root.Add(galleryPage);
            fill(galleryPage);
        }

        static VisualElement GalleryWrap()
        {
            var box = new VisualElement();
            box.style.flexDirection = FlexDirection.Row;
            box.style.flexWrap = Wrap.Wrap;
            box.style.alignItems = Align.FlexStart;
            return box;
        }

        // read from the stylesheet itself, so the page can't fall behind it
        void GalleryColours(VisualElement into)
        {
            string text = File.ReadAllText(UnityEditor.AssetDatabase.GetAssetPath(styleSheet));
            var values = new Dictionary<string, string>();
            foreach (Match m in Regex.Matches(text, @"^\s*(--[\w-]+):\s*([^;]+);", RegexOptions.Multiline)) values[m.Groups[1].Value] = m.Groups[2].Value.Trim();
            var box = GalleryWrap();
            foreach (var (name, raw) in values)
            {
                string value = raw;
                for (int hops = 0; hops < 4 && Regex.Match(value, @"^var\((--[\w-]+)\)$") is { Success: true } alias; hops++)
                    if (!values.TryGetValue(alias.Groups[1].Value, out value)) value = string.Empty;
                var rgb = Regex.Match(value, @"^rgba?\(\s*(\d+)\s*,\s*(\d+)\s*,\s*(\d+)\s*(?:,\s*([\d.]+)\s*)?\)$");
                if (!rgb.Success) continue;
                float N(int g) => float.Parse(rgb.Groups[g].Value, System.Globalization.CultureInfo.InvariantCulture);
                var cell = new VisualElement();
                cell.style.width = 200f;
                cell.style.marginBottom = 12f;
                var swatch = new VisualElement();
                swatch.style.width = 184f;
                swatch.style.height = 48f;
                swatch.style.backgroundColor = new Color(N(1) / 255f, N(2) / 255f, N(3) / 255f, rgb.Groups[4].Success ? N(4) : 1f);
                cell.Add(swatch);
                var label = Text(name);
                label.style.fontSize = 18f;
                cell.Add(label);
                box.Add(cell);
            }
            into.Add(box);
        }

        void GalleryControls(VisualElement into)
        {
            var panel = With(new VisualElement(), "panel");
            into.Add(panel);
            void Line(string name, params VisualElement[] items)
            {
                panel.Add(Text(name, "section"));
                var line = GalleryWrap();
                foreach (var item in items)
                {
                    item.style.marginRight = 16f;
                    item.style.flexShrink = 0f;
                    line.Add(item);
                }
                panel.Add(line);
            }
            VisualElement Off(Button b)
            {
                b.SetEnabled(false);
                return b;
            }
            Line("Büyük düğme", Btn("Düz", null), Btn("Birincil", null, "btn-primary"), Btn("Olumlu", null, "btn-good"), Btn("Tehlikeli", null, "btn-danger"),
                Off(Btn("Kapalı", null, "btn-primary")));
            // a big button has no width of its own (its light band is a child, so its text is not measured): the screens stretch it
            foreach (var big in panel.Query<Button>(className: "btn--lively").ToList()) big.style.width = 240f;
            Line("Küçük düğme", Btn("Düz", null, "btn-small"), Btn("Birincil", null, "btn-small", "btn-primary"), Btn("Tehlikeli", null, "btn-small", "btn-danger"),
                Off(Btn("Kapalı", null, "btn-small")));
            VisualElement Bar(params Button[] tabs)
            {
                var bar = With(new VisualElement(), "segments");
                bar.style.height = 64f;
                bar.style.width = 520f;
                foreach (var tab in tabs) bar.Add(tab);
                return bar;
            }
            Line("Sekme çubuğu", Bar(Btn("Seçili", null, "tab", "tab--active"), Btn("Sekme", null, "tab"), Btn("Sekme", null, "tab")));
            Line("Seçenek çubuğu", Bar(Btn("Seçili", null, "chip", "chip--active"), Btn("Seçenek", null, "chip"), Btn("Seçenek", null, "chip")));
            Line("Etiket", Text("ETİKET", "tag"), Text("EV SAHİBİ", "tag", "tag-host"), Text("SEN", "tag", "tag-you"), Text("HAZIR", "tag", "tag-ready"), Text("184 ms", "tag", "tag-bad"));
            var field = With(new TextField { value = "Yazı alanı" }, "field");
            field.style.width = 420f;
            var toggle = With(new Toggle("Açık") { value = true }, "toggle");
            var off = With(new Toggle("Kapalı"), "toggle");
            Line("Alan ve anahtar", field, toggle, off);
        }

        void GalleryTexts(VisualElement into)
        {
            var panel = With(new VisualElement(), "panel");
            into.Add(panel);
            foreach (string kind in new[] { "title", "header", "page-title", "section", "label", "muted", "error" })
                panel.Add(Text($"{kind}: Şoför ığdır ÇĞİÖŞÜ 0123456789", kind));
        }

        void GalleryIcons(VisualElement into)
        {
            var box = GalleryWrap();
            foreach (HudIcon icon in Enum.GetValues(typeof(HudIcon)))
            {
                if (icon == HudIcon.None) continue;
                var cell = new VisualElement();
                cell.style.width = 150f;
                cell.style.marginBottom = 16f;
                cell.style.alignItems = Align.Center;
                var picture = With(new VisualElement(), HudSlots.IconClass(icon));
                picture.style.width = picture.style.height = 64f;
                cell.Add(picture);
                var name = Text(icon.ToString());
                name.style.fontSize = 18f;
                cell.Add(name);
                box.Add(cell);
            }
            into.Add(box);
        }
    }
}
#endif
