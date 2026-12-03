using System;
using System.Collections.Generic;
using System.Linq;
using CarParty.Audio;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Localization;
using CarParty.Networking;
using CarParty.Modes.Hud;
using CarParty.Players;
using CarParty.UI.Hud;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    public partial class GameUI
    {
        // ================= HUD =================

        // The race package's own pieces (M-01): red light's lamp under the header, the screen's edge in its colour.
        RaceHud raceHud;
        // The combat race's (M-02): an EMP's shuffled controls, under the middle's warning.
        CombatRaceHud combatHud;
        // Numbers popping up over the slots (the derby's damage, the points modes' gains).
        HudPopups popups;
        // The points modes' (M-08): the paint war's stacked strip under the header, the drift combo plate over the slots.
        PointsHud pointsHud;
        // The bomb's (M-04): a red vignette while this car holds a bomb, beating faster as the fuse burns down.
        BombHud bombHud;
        // The dyno's (M-09): a rev counter and the gear where the speed is (the keys are on the hall's screen).
        DynoHud dynoHud;

        // The go word after 3-2-1: when it came up (-1: not up), and whether it is up now.
        float goSince = -1f;
        bool goShowing;
        const float GoSeconds = 0.75f;
        // The countdown's climb: 2 in the game's yellow, 1 (and nothing hotter) in red-orange.
        static readonly Color CountWarm = new(1f, 0.78f, 0.17f);
        static readonly Color CountHot = new(1f, 0.44f, 0.39f); // --red-text

        // The round's twist where nobody misses it: a banner under 3-2-1 that throbs with every number and stays a
        // moment into the round, then a chip under the clock for the rest of it.
        void RefreshTwist(GameManager gm, bool inMatch, GameState state, bool card)
        {
            bool playing = inMatch && state == GameState.Playing;
            if (playing && !wasPlaying) twistSince = Time.unscaledTime;
            wasPlaying = playing;
            var twist = inMatch && gm ? gm.Mutator : RoundMutator.None;
            bool twisted = twist != RoundMutator.None && inMatch && state is GameState.Countdown or GameState.Playing;
            float intoRound = playing ? Time.unscaledTime - twistSince : 0f;
            bool banner = twisted && !card && (state == GameState.Countdown || intoRound < TwistBannerAfterStart);
            Show(twistBanner, banner);
            Show(twistChip, twisted && playing && !banner);
            // Once 3-2-1 is over the banner stays where it was: the countdown keeps its room, just unseen.
            bool holdRoom = banner && state == GameState.Playing && !goShowing;
            if (holdRoom) countdown.style.display = DisplayStyle.Flex;
            countdown.style.visibility = holdRoom ? Visibility.Hidden : Visibility.Visible;
            if (!twisted) return;

            string name = GameManager.MutatorTitle(twist);
            SetText(twistName, name);
            SetText(twistHint, GameManager.MutatorHint(twist));
            SetText(twistChip, Loc.T("ui.twist.chip", ("a", name)));
            if (!banner) return;
            float pulse;
            if (state == GameState.Countdown)
            {
                // With every number of 3-2-1, a beat.
                float left = gm.StateTimeRemaining;
                float beat = Mathf.Clamp01((left - Mathf.Floor(left) - 0.75f) / 0.25f);
                pulse = 1f + 0.12f * beat * beat;
                twistBanner.style.opacity = 1f;
            }
            else
            {
                // Still once the round runs: it only fades (a constant breathing reads as filler).
                pulse = 1f;
                twistBanner.style.opacity = Mathf.Clamp01((TwistBannerAfterStart - intoRound) / 0.5f);
            }
            twistBanner.style.scale = new Scale(new Vector3(pulse, pulse, 1f));
        }

        Label loadingRule;
        GlyphText loadingKeys;

        // A mode's rule in one line: its instructions up to the first full stop or exclamation mark.
        static string FirstRule(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            int end = text.IndexOfAny(new[] { '!', '.' });
            return end > 0 ? text.Substring(0, end + 1) : text;
        }

        void BuildHud()
        {
            hud = With(new VisualElement(), "cp-layer");
            hud.pickingMode = PickingMode.Ignore;
            speedLines = new SpeedLines();
            hud.Add(speedLines);
            impactFlash = With(new VisualElement(), "cp-layer", "impact-flash");
            impactFlash.style.opacity = 0f;
            hud.Add(impactFlash);
            raceHud = new RaceHud();
            hud.Add(raceHud.Frame);
            bombHud = new BombHud();
            hud.Add(bombHud.Vignette);
            worldLabels = new WorldLabels();
            hud.Add(worldLabels);
            arrows = new HudArrows();
            hud.Add(arrows);

            // Top left: zone G, the local player's own value ("4/8"), at the head of zone A, the round's standings by
            // its own measure (the match points are zone C's) - the two read together.
            var topLeft = With(new VisualElement(), "hud-left");
            personalPlate = new HudPersonalPlate();
            topLeft.Add(personalPlate);
            tower = new HudTower();
            topLeft.Add(tower);
            hud.Add(topLeft);
            // Zone C: the match points, the round's twist under them.
            matchStrip = new HudMatchStrip();
            hud.Add(matchStrip);

            hudTop = With(new VisualElement(), "hud-top");
            hudTitle = Text("", "hud-text", "hud-title");
            hudStatus = Text("", "hud-text", "hud-status");
            hudTop.Add(hudTitle);
            // Zone B: under the clock, the goal line (counters, chips); the mode's old one-line status only for the
            // modes not moved to the HUD data yet.
            header = new HudHeader();
            hudTop.Add(header);
            progressStrip = new HudProgressStrip();
            hudTop.Add(progressStrip);
            hudTop.Add(raceHud.Lamp);
            pointsHud = new PointsHud();
            hudTop.Add(pointsHud.Strip);
            hudTop.Add(hudStatus);
            twistChip = Text("", "twist-chip");
            matchStrip.Hold(twistChip);
            hud.Add(hudTop);

            hudCenter = With(new VisualElement(), "hud-center");
            countdown = Text("", "hud-text", "countdown");
            announce = Text("", "hud-text", "announce");
            subAnnounce = Text("", "hud-text", "sub-announce");
            hudCenter.Add(countdown);
            twistBanner = With(new VisualElement(), "twist-banner");
            twistBanner.pickingMode = PickingMode.Ignore;
            twistBanner.Add(Loc.Bind(Text("", "twist-banner-tag"), "ui.twist.tag"));
            twistName = Text("", "twist-banner-name");
            twistHint = Text("", "twist-banner-hint");
            twistBanner.Add(twistName);
            twistBanner.Add(twistHint);
            hudCenter.Add(twistBanner);
            hudCenter.Add(announce);
            hudCenter.Add(subAnnounce);
            combatHud = new CombatRaceHud();
            hudCenter.Add(combatHud.Plate);
            centerEvents = new HudCenter();
            hudCenter.Add(centerEvents);
            hud.Add(hudCenter);
            modeCard = new ModeCard();
            hud.Add(modeCard);
            roundShow = new RoundShow();
            hud.Add(roundShow);
            votePanel = new VotePanel();
            hud.Add(votePanel);
            feed = new MatchFeed();
            hud.Add(feed);
            scoreTable = new HudScoreTable();
            hud.Add(scoreTable);

            // A mini game played for the first time: its full rules through the start of its first round.
            howTo = With(new VisualElement(), "how-to", "anim-in", "pop");
            howToTitle = Text("", "how-to-title");
            howToText = Text("", "how-to-text");
            var howToHead = With(Row(Loc.Bind(Text("", "how-to-caption"), "ui.howto.caption"), howToTitle), "how-to-head");
            howTo.Add(howToHead);
            howTo.Add(howToText);
            Show(howTo, false);
            hud.Add(howTo);

            Modes.Hud.HudEvents.Raised -= OnHudEvent;
            Modes.Hud.HudEvents.Raised += OnHudEvent;

            // Bottom centre, where the eye is while driving: zone F, the items and abilities as named cards (none: no
            // plate), the plate's hint when it helps, the old line (a mode not moved yet, watching, the drone), the keys.
            var bottom = With(new VisualElement(), "hud-bottom");
            popups = new HudPopups();
            bottom.Add(popups);
            bottom.Add(pointsHud.Combo);
            slots = new HudSlots();
            bottom.Add(slots);
            bottom.Add(personalPlate.Hint);
            personal = Text("", "hud-text", "hud-personal");
            hint = With(new GlyphText(), "hud-text", "hud-hint");
            bottom.Add(personal);
            bottom.Add(hint);
            hud.Add(bottom);

            speedo = With(new VisualElement(), "speedo");
            speed = Text("0", "hud-text", "speed");
            speedo.Add(Row(speed, Loc.Bind(Text("", "hud-text", "speed-unit"), () => " " + Loc.T("unit.kmh.short"))));
            var bar = boostBar = With(new VisualElement(), "bar");
            boostFill = With(new VisualElement(), "bar-fill");
            bar.Add(boostFill);
            speedo.Add(bar);
            boostText = Text("", "hud-text", "boost-text");
            speedo.Add(boostText);

            // The shut exhaust's tank (the night hunt's hiders, Alt): like the boost's, under it.
            muffleRow = With(new VisualElement(), "muffle-row");
            muffleText = Text("", "hud-text", "muffle-text");
            var muffleBar = With(new VisualElement(), "bar", "muffle-bar");
            muffleFill = With(new VisualElement(), "bar-fill", "bar-fill--muffle");
            muffleBar.Add(muffleFill);
            muffleRow.Add(muffleText);
            muffleRow.Add(muffleBar);
            speedo.Add(muffleRow);
            hud.Add(speedo);
            dynoHud = new DynoHud();
            hud.Add(dynoHud.Tach);

            foreach (var e in hud.Query<VisualElement>().ToList()) e.pickingMode = PickingMode.Ignore;
            root.Add(hud);

            // The loading screen, for every wait: the next game's map loading (its logo on the grass, its name), and
            // joining or setting up a room (what is going on, and a way out). Cars running round a dirt track instead
            // of a spinning ring.
            loadingPanel = With(new VisualElement(), "loading-panel");
            loadingTrack = With(new LoadingTrack(), "loading-track");
            loadingLogo = With(new VisualElement(), "loading-logo");
            loadingLogo.pickingMode = PickingMode.Ignore;
            loadingTrack.Add(loadingLogo);
            // The logo fills most of the grass, whatever size the track comes out.
            loadingTrack.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                var box = loadingTrack.contentRect;
                float side = Mathf.Min(box.width, box.height) * 0.36f;
                loadingLogo.style.width = side;
                loadingLogo.style.height = side;
                loadingLogo.style.left = box.center.x - side * 0.5f;
                loadingLogo.style.top = box.center.y - side * 0.5f;
            });
            loadingMode = Text("", "loading-mode");
            loadingTitle = Text("", "loading-title");
            loadingCancel = Loc.Bind(Btn("", () => SessionManager.Instance.LeaveRoom(), "loading-cancel"), "ui.loading.cancel");
            loadingPanel.Add(loadingTrack);
            // A map change instead: every player's car on a road, as far along as their machine has loaded.
            loadingRace = With(new LoadingRace(), "loading-race");
            loadingPanel.Add(loadingRace);
            loadingPanel.Add(loadingMode);
            // The next game's rule in one line and the keys every game uses, for whoever misses its card (A-04).
            loadingRule = Text("", "loading-rule");
            loadingPanel.Add(loadingRule);
            loadingKeys = With(GlyphText.FromKey("loading.keys"), "loading-keys");
            loadingPanel.Add(loadingKeys);
            loadingPanel.Add(loadingTitle);
            loadingPanel.Add(loadingCancel);
            Show(loadingPanel, false);
            root.Add(loadingPanel);
        }

        // Every player (bots too, who load with the host), in their slots' order: their own car and their machine's progress.
        void RefreshLoadingRace(GameManager gm)
        {
            int token = gm.MapToken;
            if (token != raceToken)
            {
                raceToken = token;
                loadingRace.Restart();
            }
            var library = Progression.FindLibrary();
            racers.Clear();
            foreach (var p in NetworkPlayer.All.Where(p => p).OrderBy(p => p.Slot))
                racers.Add(new LoadingRace.Racer
                {
                    name = p.DisplayName, color = p.Color, car = LoadingCarPortraits.Get(library, p.CarModel, p.Color),
                    progress = p.LoadProgress(token), local = p == NetworkPlayer.Local,
                });
            loadingRace.Refresh(racers);
        }

        void RefreshHud()
        {
            var gm = GameManager.Instance;
            bool inMatch = view == View.Match && gm;
            var state = inMatch ? gm.State : GameState.Lobby;

            HudDemo.Poll();
            RefreshShow(gm, inMatch, state);

            // Speedometer and boost of the car this machine drives.
            if (!offlineCar && view == View.Main && Time.unscaledTime >= nextOfflineCarLook)
            {
                nextOfflineCarLook = Time.unscaledTime + 0.5f;
                var driver = FindAnyObjectByType<LocalCarDriver>();
                if (driver) offlineCar = driver.GetComponent<CarController>();
            }
            CarController myCar = NetworkPlayer.Local ? NetworkPlayer.Local.Car
                : offlineCar && offlineCar.isActiveAndEnabled ? offlineCar : null;
            Show(speedo, myCar && myCar.IsInWorld && view != View.Connecting && !(view is View.Room or View.Main && menuOpen) && !dynoHud.Shown);
            if (myCar)
            {
                int kmh = Mathf.RoundToInt(Mathf.Abs(myCar.ForwardSpeed) * 3.6f);
                if (kmh != shownSpeed)
                {
                    shownSpeed = kmh;
                    SetText(speed, kmh.ToString());
                }
                float boost = NetworkPlayer.Local ? NetworkPlayer.Local.BoostNormalized : myCar.BoostNormalized;
                boostFill.style.width = Length.Percent(boost * 100f);
                if (boost < 0.95f) boostFlashArmed = true;
                else if (boost >= 0.999f && boostFlashArmed)
                {
                    boostFlashArmed = false;
                    Flash(boostBar, "bar--flash", 160);
                    SoundBank.Play2D(SoundBank.UiBoostReady, 0.45f);
                }
                // Run dry: the tank waits before it fills again; how long, under the bar.
                bool muffle = myCar.MuffleAllowed;
                Show(muffleRow, muffle);
                if (muffle)
                {
                    float tank = myCar.MuffleNormalized;
                    muffleFill.style.width = Length.Percent(tank * 100f);
                    muffleFill.EnableInClassList("bar-fill--muffle-on", myCar.IsMuffled);
                    muffleText.EnableInClassList("muffle-text--empty", tank <= 0.01f);
                    SetText(muffleText, Loc.T(myCar.IsMuffled ? "ui.muffle.on" : tank <= 0.01f ? "ui.muffle.empty" : "ui.muffle.ready", ("a", 40)));
                }
                // Waiting since the last boost: grey once run dry, the seconds to the refill under the bar either way.
                float wait = myCar.BoostEmptyFor;
                boostFill.EnableInClassList("bar-fill--empty", wait > 0f && boost <= 0.001f);
                int refill = wait > 0f ? Mathf.CeilToInt(wait) : 0;
                if (refill != shownRefill)
                {
                    shownRefill = refill;
                    SetText(boostText, refill > 0 ? Loc.T("ui.boost.refill", ("a", refill)) : string.Empty);
                }
                Show(boostText, wait > 0f);
            }

            bool loading = inMatch && state == GameState.Loading;
            bool joining = view is View.Connecting or View.Syncing;
            // In the room with its park not here yet (opening the room, back from a match).
            bool park = view == View.Room && gm && gm.LobbyLoading;
            Show(loadingPanel, loading || joining || park);
            int dot = (int)(Time.unscaledTime * 2f) % 3;
            if (loading)
            {
                var mode = gm.Mode;
                var icon = mode ? ModeIcon(mode) : null;
                loadingLogo.style.backgroundImage = icon ? new StyleBackground(icon) : new StyleBackground(StyleKeyword.None);
                SetText(loadingMode, mode ? mode.DisplayName : string.Empty);
                SetText(loadingRule, mode ? FirstRule(mode.Instructions) : string.Empty);
                SetText(loadingTitle, Loc.T("ui.loading.map") + Dots[dot]);
            }
            else if (joining)
            {
                var session = SessionManager.Instance;
                string status = view == View.Syncing ? Loc.T("ui.loading.syncing") : session && !string.IsNullOrEmpty(session.StatusMessage)
                    ? session.StatusMessage.TrimEnd('.', '…') : Loc.T("ui.loading.connecting");
                loadingLogo.style.backgroundImage = new StyleBackground(StyleKeyword.None);
                SetText(loadingMode, string.Empty);
                SetText(loadingTitle, status + Dots[dot]);
            }
            else if (park)
            {
                loadingLogo.style.backgroundImage = new StyleBackground(StyleKeyword.None);
                SetText(loadingMode, string.Empty);
                SetText(loadingTitle, Loc.T("ui.loading.room") + Dots[dot]);
            }
            Show(loadingMode, loading);
            Show(loadingRule, loading && !string.IsNullOrEmpty(loadingRule.text));
            Show(loadingKeys, loading);
            Show(loadingCancel, joining);
            bool race = (loading || park) && gm;
            Show(loadingRace, race);
            Show(loadingTrack, !race);
            if (race) RefreshLoadingRace(gm);

            bool zones = inMatch && !loading && state != GameState.MatchEnd;
            Show(tower, zones);
            Show(matchStrip, zones);
            if (zones) matchStrip.Refresh(gm);
            // The full match table while Tab is held (not while typing, nor over a menu).
            bool table = zones && !menuOpen && !CarInput.Blocked
                && (Controls.KeyBindings.IsPressed("Table") || Controls.PadInput.SelectHeld);
            Show(scoreTable, table);
            if (table) scoreTable.Refresh(gm, tower.Entries);

            // The mode's card first in the countdown, then 3-2-1 with the mode's line up top.
            bool card = inMatch && state == GameState.Countdown && gm.StateTimeRemaining > gm.CountdownSeconds;
            modeCard.Refresh(gm, inMatch);
            bool topInMatch = inMatch && !card && state is GameState.Playing or GameState.Countdown;
            Show(hudTop, topInMatch || (HudDemo.Active && !menuOpen));
            Show(hudTitle, inMatch);
            if (!inMatch)
            {
                Show(header, HudDemo.Active);
                Show(hudStatus, false);
            }
            if (inMatch)
            {
                int t = Mathf.CeilToInt(state == GameState.Playing ? gm.RoundTimeRemaining : gm.Mode.TimeRemaining);
                int clock = state == GameState.Playing ? t : -1;
                if (clock != shownClock || gm.Mode != shownClockMode)
                {
                    shownClock = clock;
                    shownClockMode = gm.Mode;
                    SetText(hudTitle, clock >= 0 ? $"{gm.Mode.DisplayName}   {t / 60}:{t % 60:00}" : gm.Mode.DisplayName);
                }
                // The last ten seconds: the clock goes red and ticks, a beat on every second.
                bool hurry = state == GameState.Playing && t <= 10 && t > 0;
                hudTitle.EnableInClassList("hud-title--hurry", hurry);
                if (hurry && t != lastTimerSecond)
                {
                    Flash(hudTitle, "hud-title--beat", 110);
                    SoundBank.Play2D(SoundBank.BombTick, t <= 3 ? 0.7f : 0.45f);
                }
                lastTimerSecond = hurry ? t : -1;
                // The old one-line status: the rules in the countdown; while playing only for a mode still on text.
                bool legacy = gm.Mode.HudLayout == HudArchetype.Legacy;
                if (Time.unscaledTime >= nextModeLines || state != GameState.Playing)
                    SetText(hudStatus, state == GameState.Countdown ? gm.Mode.Instructions
                        : legacy ? WithoutClock(gm.ModeStatus, t) : string.Empty);
                Show(hudStatus, !string.IsNullOrEmpty(hudStatus.text));
                Show(header, state == GameState.Playing);
            }

            // The go: a short word the moment the round starts, then gone.
            if (inMatch && state == GameState.Countdown) goSince = -1f;
            else if (inMatch && state == GameState.Playing && goSince < 0f && shownCountdown > 0) goSince = Time.unscaledTime;
            else if (!inMatch || state != GameState.Playing) goSince = -1f;
            float goAge = goSince >= 0f ? Time.unscaledTime - goSince : float.MaxValue;
            goShowing = goAge < GoSeconds;
            Show(countdown, inMatch && ((state == GameState.Countdown && !card) || goShowing));
            if (inMatch && state == GameState.Countdown)
            {
                float left = gm.StateTimeRemaining;
                int number = Mathf.CeilToInt(left);
                if (number != shownCountdown)
                {
                    shownCountdown = number;
                    SetText(countdown, number.ToString());
                    countdown.style.fontSize = StyleKeyword.Null;
                    // 3, 2, 1 climb: each one bigger and hotter than the last (white, the game's yellow, red-orange).
                    countdown.style.color = number <= 1 ? CountHot : number == 2 ? CountWarm : Color.white;
                }
                // Each number punches in and settles in its first quarter second; the later ones punch harder.
                float punch = Mathf.Clamp01((left - Mathf.Floor(left) - 0.75f) / 0.25f);
                float size = number <= 1 ? 1.22f : number == 2 ? 1.1f : 1f;
                float scale = size * (1f + (0.3f + 0.12f * (3 - Mathf.Clamp(number, 1, 3))) * punch * punch);
                countdown.style.scale = new Scale(new Vector3(scale, scale, 1f));
                countdown.style.opacity = 1f - punch * 0.6f;
            }
            else if (goShowing)
            {
                if (shownCountdown != 0)
                {
                    shownCountdown = 0;
                    SetText(countdown, Loc.T("hud.go"));
                    countdown.style.color = CountWarm;
                    countdown.style.fontSize = 150f; // a word, not a digit: smaller type in the same box
                }
                // Lands big, settles, and fades in its last third.
                float t = goAge / GoSeconds;
                float scale = Mathf.Lerp(1.35f, 1f, Mathf.Clamp01(t / 0.18f));
                countdown.style.scale = new Scale(new Vector3(scale, scale, 1f));
                countdown.style.opacity = Mathf.Clamp01((1f - t) / 0.35f);
            }
            else if (shownCountdown == 0) shownCountdown = -1;
            RefreshTwist(gm, inMatch, state, card);

            // The round's end is the RoundShow's (the banner, the standings).
            bool roundEnd = inMatch && state == GameState.RoundEnd;
            if (roundEnd || !(inMatch && state == GameState.Playing))
            {
                Show(announce, false);
                Show(subAnnounce, false);
            }
            else if (centerEvents.Busy)
            {
                // An event has the middle for a moment; the mode's own text waits.
                Show(announce, false);
                Show(subAnnounce, false);
            }
            else if (NetworkPlayer.Local && Time.unscaledTime >= nextModeLines)
            {
                // The mode's big middle text: the number to stand on, the key to press... (keys rendered here, in
                // this machine's language, for a mode on the HUD data).
                string main, sub;
                if (gm.Mode.HudLayout == HudArchetype.Legacy) (main, sub) = gm.Mode.CenterText(NetworkPlayer.Local);
                else
                {
                    var (bigText, smallText) = gm.Mode.HudCenter(NetworkPlayer.Local);
                    main = bigText.Render();
                    sub = smallText.Render();
                }
                bool any = !string.IsNullOrEmpty(main) || !string.IsNullOrEmpty(sub);
                Show(announce, !string.IsNullOrEmpty(main));
                Show(subAnnounce, !string.IsNullOrEmpty(sub));
                if (any)
                {
                    SetText(announce, main ?? string.Empty);
                    announce.style.color = Color.white;
                    SetText(subAnnounce, sub ?? string.Empty);
                }
            }

            Show(resultsPanel, inMatch && state == GameState.MatchEnd);
            if (inMatch && state == GameState.MatchEnd) RefreshResults(gm);
            else
            {
                resultsXpSince = -1f;
                resultsAskedBack = false;
            }

            // The mode's lines (its status, the middle text, this player's) a few times a second: they are new strings
            // every time they are asked for.
            if (Time.unscaledTime >= nextModeLines)
            {
                nextModeLines = Time.unscaledTime + 0.1f;
                var local = NetworkPlayer.Local;
                bool playingNow = inMatch && state == GameState.Playing && local;
                if (zones) tower.Refresh(gm);
                bool demo = HudDemo.Active;
                if ((inMatch && state == GameState.Playing) || demo)
                    header.Refresh(inMatch ? gm.Mode : null, playingSince >= 0f ? Time.unscaledTime - playingSince : 0f, demo);
                RefreshSharedPieces(gm, inMatch && state == GameState.Playing && local, demo);
                raceHud.Refresh(inMatch && state == GameState.Playing ? gm.Mode : null);
                combatHud.Refresh(inMatch && state == GameState.Playing ? gm.Mode : null, local);
                bool legacyMode = !inMatch || gm.Mode.HudLayout == HudArchetype.Legacy;
                string mine = playingNow && legacyMode ? gm.Mode.DescribeForPlayer(local) : string.Empty;
                bool watching = (chaseCamera && chaseCamera.IsSpectating) || (Modes.ChaosDrone.Instance && Modes.ChaosDrone.Instance.Flying && inMatch);
                bool plate = playingNow && !legacyMode && !watching && personalPlate.Refresh(gm.Mode, local);
                if (!plate) personalPlate.Hide();
                if (chaseCamera && chaseCamera.IsSpectating)
                    mine = chaseCamera.SpectatedPlayer ? Loc.T("ui.spectate.player", ("player", chaseCamera.SpectatedPlayer.DisplayName)) : Loc.T("ui.spectate.waiting");
                var drone = Modes.ChaosDrone.Instance;
                if (drone && drone.Flying && inMatch && gm.Mode.ChaosFollowsTarget)
                {
                    // Riding along with a racer: whose race it is spoiling, and when it can again.
                    string who = drone.Target ? drone.Target.DisplayName : Loc.T("ui.spectate.waiting");
                    mine = drone.ReadyIn > 0f ? Loc.T("ui.drone.follow.wait", ("player", who), ("b", Mathf.CeilToInt(drone.ReadyIn)))
                        : Loc.T("ui.drone.follow.ready", ("player", who));
                }
                else if (drone && drone.Flying && inMatch)
                {
                    string what = Modes.ChaosDrone.KindName(gm.Mode.Chaos);
                    mine = drone.ReadyIn > 0f ? Loc.T("ui.drone.wait", ("a", what), ("b", Mathf.CeilToInt(drone.ReadyIn))) : Loc.T("ui.drone.ready", ("a", what));
                }
                SetText(personal, mine);
                Show(personal, !string.IsNullOrEmpty(mine));
            }

            // The key hints, built again only when what they list changes (the device and the bindings redraw them
            // on their own, see GlyphText). Actions, never keys: {Boost} is Shift or the pad's button (UI_HUD_PLAN 12).
            bool flying = Modes.ChaosDrone.Instance && Modes.ChaosDrone.Instance.Flying;
            bool riding = flying && gm && gm.IsSpawned && gm.Mode && gm.Mode.ChaosFollowsTarget;
            var inputs = (view, menuOpen, inMatch, chaseCamera ? chaseCamera.ModeName : null, chaseCamera && chaseCamera.IsSpectating, flying, riding);
            if (inputs == helpInputs && helpLanguage == Loc.Language) return;
            helpInputs = inputs;
            helpLanguage = Loc.Language;
            string help = view switch
            {
                View.Main when !menuOpen => HintText("ui.help.free"),
                View.Room when !menuOpen => HintText("ui.help.room"),
                _ => string.Empty,
            };
            if (!menuOpen && chaseCamera && (inMatch || help.Length > 0))
                help += (help.Length > 0 ? "\n" : "") + HintText(inMatch ? "ui.help.camera.match" : "ui.help.camera").Replace("{camera}", chaseCamera.ModeName)
                    + (chaseCamera.IsSpectating ? "   ·   " + HintText("ui.help.spectate") : "");
            if (!menuOpen && flying) help = HintText(riding ? "ui.help.drone.follow" : "ui.help.drone");
            hint.Template = help;
            Show(hint, help.Length > 0);
        }

        string helpLanguage;

        // A hint row's text with its {Action}s left in place for the glyphs (Loc would write them as plain labels).
        static string HintText(string key)
        {
            var hook = Loc.ActionText;
            Loc.ActionText = null;
            try
            {
                return Loc.T(key);
            }
            finally
            {
                Loc.ActionText = hook;
            }
        }

        // The modes' lines end on the time left ("· 262 sn"), which the title already shows: that part is dropped
        // here (only a bare "N sn" within a second of the clock, so a mode's own countdowns stay). Until the modes
        // hand the HUD data instead of text (H-01), this is where the repeat goes.
        static readonly string[] StatusSeparator = { "   ·   " };

        static string WithoutClock(string status, int secondsLeft)
        {
            string unit = Loc.T("unit.seconds", ("v", string.Empty)); // " sn", " s": the status is in this machine's language
            if (string.IsNullOrEmpty(status) || unit.Trim().Length == 0 || !status.Contains(unit)) return status;
            var parts = status.Split(StatusSeparator, StringSplitOptions.None);
            var kept = new List<string>(parts.Length);
            foreach (var part in parts)
            {
                string s = part.Trim();
                if (s.EndsWith(unit) && int.TryParse(s.Substring(0, s.Length - unit.Length), out int n) && Mathf.Abs(n - secondsLeft) <= 1)
                    continue;
                kept.Add(part);
            }
            return kept.Count == parts.Length ? status : string.Join(StatusSeparator[0], kept);
        }

        // The shared pieces (H-03), a few times a second: the mode's slots, arrows and progress (or the demo's, F9).
        void RefreshSharedPieces(GameManager gm, bool playing, bool demo)
        {
            var local = NetworkPlayer.Local;
            bool watching = (chaseCamera && chaseCamera.IsSpectating) || (Modes.ChaosDrone.Instance && Modes.ChaosDrone.Instance.Flying);

            slotData.Clear();
            arrowTargets.Clear();
            progressDots.Clear();
            if (demo)
            {
                HudDemo.FillSlots(slotData);
                var car = local ? local.Car : offlineCar;
                if (car) HudDemo.FillArrows(car.transform.position, arrowTargets);
                HudDemo.FillProgress(progressDots);
            }
            else if (playing && gm && gm.Mode)
            {
                if (!watching)
                {
                    gm.Mode.FillHudSlots(local, slotData);
                    gm.Mode.FillHudArrows(local, arrowTargets);
                }
                // The strip from the tower's rows: every car that has a place along the course.
                foreach (var e in tower.Entries)
                    if (e.Player && e.Progress >= 0f)
                        progressDots.Add(new HudProgressStrip.Dot
                        {
                            Id = e.Player.NetworkObjectId,
                            Color = e.Player.Color,
                            Progress = e.Progress,
                            Local = e.Player == local,
                            Finished = e.State == Modes.Hud.HudRankState.Finished,
                        });
            }
            slots.Refresh(slotData);
            progressStrip.Refresh(progressDots);
        }

        // A mode's event, on this machine: the feed's line (two names, an icon) or the middle's, one at a time.
        void OnHudEvent(Modes.Hud.HudEvent e)
        {
            if (e.Place == Modes.Hud.HudEventPlace.Center) centerEvents?.Push(e.Text, e.Sub);
            else if (e.Place == Modes.Hud.HudEventPlace.Popup) popups?.Push(e.Text, e.Tone);
            else feed?.Push(e);
        }

        // ================= The show =================

        void RefreshShow(GameManager gm, bool inMatch, GameState state)
        {
            bool loadingScreen = view is View.Connecting or View.Syncing || inMatch && state == GameState.Loading;
            // Plates in the room and in a match (not on the title, nor under a loading screen); the room shows who is ready.
            worldLabels.Refresh(!loadingScreen && (view == View.Room || inMatch && state != GameState.MatchEnd) && !(view == View.Main), view == View.Room);
            roundShow.Refresh(gm, inMatch);
            votePanel.Refresh(gm, inMatch);
            feed.Tick();
            centerEvents.Tick();
            if (HudDemo.Active) HudDemo.Tick(centerEvents, feed);
            popups.Tick();
            // Every frame: the drift combo counts up as the car slides (and shakes when it is lost).
            pointsHud.Refresh(inMatch && state == GameState.Playing && gm ? gm.Mode : null);
            bombHud.Refresh(inMatch && state == GameState.Playing && gm ? gm.Mode : null, NetworkPlayer.Local);
            dynoHud.Refresh(inMatch && state == GameState.Playing && gm ? gm.Mode : null);
            if (!inMatch && !HudDemo.Active)
            {
                centerEvents.Clear();
                popups.Clear();
            }
            // The edge arrows follow the camera every frame (their targets come a few times a second).
            var arrowCar = NetworkPlayer.Local ? NetworkPlayer.Local.Car : offlineCar;
            bool showArrows = arrowTargets.Count > 0 && !(menuOpen && view != View.Match) && !loadingScreen;
            Show(arrows, showArrows);
            if (showArrows) arrows.Refresh(arrowTargets, Camera.main, arrowCar ? arrowCar.transform.position : Vector3.zero);
            Show(feed, view == View.Room || inMatch);
            feed.EnableInClassList("match-feed--room", view == View.Room && menuOpen); // beside the room panel, not over it

            // A player out of the round for a moment (not a reset's blink): in the feed once.
            if (inMatch && state == GameState.Playing)
            {
                foreach (var p in gm.Players)
                {
                    if (!p) continue;
                    ulong id = p.NetworkObjectId;
                    if (p.IsInWorld)
                    {
                        outSince.Remove(id);
                        outReported.Remove(id);
                        continue;
                    }
                    if (!outSince.TryGetValue(id, out float since)) outSince[id] = since = Time.unscaledTime;
                    if (Time.unscaledTime - since > 0.8f && outReported.Add(id))
                        feed.Push(p.DisplayName, Loc.T(p == NetworkPlayer.Local ? "ui.feed.out.you" : "ui.feed.out"), p.Color);
                }
            }
            else
            {
                outSince.Clear();
                outReported.Clear();
            }
            if (!inMatch)
            {
                if (view != View.Room) feed.Clear();
            }

            // A new mini game's rules, through the first 14 s of its first round here.
            bool playing = inMatch && state == GameState.Playing && gm.Mode;
            if (playing && playingSince < 0f) playingSince = Time.unscaledTime;
            if (!playing) playingSince = -1f;
            bool teach = playing && ModeIntro.IsNew(gm.Mode) && Time.unscaledTime - playingSince < 14f;
            if (teach)
            {
                SetText(howToTitle, gm.Mode.DisplayName);
                SetText(howToText, gm.Mode.Instructions);
            }
            else if (playing && ModeIntro.IsNew(gm.Mode)) ModeIntro.MarkSeen(gm.Mode);
            if (inMatch && state == GameState.RoundEnd && gm.Mode) ModeIntro.MarkSeen(gm.Mode);
            Show(howTo, teach && !menuOpen);

            // The car this machine drives: its hits flash the screen's edges, its boost streams lines past.
            var car = NetworkPlayer.Local ? NetworkPlayer.Local.Car : offlineCar;
            if (car != bumpedCar)
            {
                if (bumpedCar) bumpedCar.Bumped -= OnLocalBumped;
                bumpedCar = car;
                if (bumpedCar) bumpedCar.Bumped += OnLocalBumped;
            }
            impact = Mathf.MoveTowards(impact, 0f, Time.unscaledDeltaTime * 2f);
            impactFlash.style.opacity = impact;
            float boosting = car && car.IsBoosting && car.IsInWorld && !(menuOpen && view is View.Main or View.Match)
                ? Mathf.InverseLerp(8f, 40f, Mathf.Abs(car.ForwardSpeed)) : 0f;
            speedLines.Tick(boosting);
        }

        // A real hit on this machine's car: the harder, the brighter the edges. Shoves and nudges (sumo, derby
        // trading paint) show nothing, and one flash at a time, so it keeps meaning "that one hurt".
        void OnLocalBumped(CarController other, float strength)
        {
            if (strength < ImpactMinSpeed || Time.unscaledTime < nextImpactFlash) return;
            nextImpactFlash = Time.unscaledTime + ImpactCooldown;
            impact = Mathf.Max(impact, Mathf.Clamp((strength - ImpactMinSpeed) / 30f, 0.18f, 0.5f));
        }

        float nextImpactFlash;
        const float ImpactMinSpeed = 13f, ImpactCooldown = 0.9f;

    }
}
