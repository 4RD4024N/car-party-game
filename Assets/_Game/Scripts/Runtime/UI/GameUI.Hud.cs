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
        RaceHud raceHud;
        CombatRaceHud combatHud;
        HudPopups popups;
        PointsHud pointsHud;
        BombHud bombHud;
        DynoHud dynoHud;
        MineRadar mineRadar;
        MiniMap miniMap;
        BustGauge bustGauge;
        VisualElement hudBottom;

        // -1 when the go word is not up
        float goSince = -1f;
        bool goShowing;
        const float GoSeconds = 0.75f;
        /// <summary>The plain HUD names the mode this long into the round, then only the clock stays.</summary>
        const float NameFor = 4f;
        static readonly Color CountWarm = new(1f, 0.78f, 0.17f);
        static readonly Color CountGo = new(0.47f, 0.925f, 0.627f); // --green-text
        static readonly Color CountHot = new(1f, 0.44f, 0.39f); // --red-text

        // banner under 3-2-1, then a chip under the clock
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
            // keep the countdown's room so the banner doesn't shift
            bool holdRoom = banner && state == GameState.Playing && !goShowing;
            if (holdRoom) countdown.style.display = DisplayStyle.Flex;
            countdown.style.visibility = holdRoom ? Visibility.Hidden : Visibility.Visible;
            if (!twisted) return;

            string name = GameManager.MutatorTitle(twist);
            SetText(twistName, name);
            SetText(twistHint, GameManager.MutatorHint(twist));
            SetText(twistChip, plainHud ? name : Loc.T("ui.twist.chip", ("a", name)));
            if (!banner) return;
            float pulse;
            if (state == GameState.Countdown)
            {
                float left = gm.StateTimeRemaining;
                float beat = Mathf.Clamp01((left - Mathf.Floor(left) - 0.75f) / 0.25f);
                pulse = 1f + 0.12f * beat * beat;
                twistBanner.style.opacity = 1f;
            }
            else
            {
                // only fades once the round runs
                pulse = 1f;
                twistBanner.style.opacity = Mathf.Clamp01((TwistBannerAfterStart - intoRound) / 0.5f);
            }
            twistBanner.style.scale = new Scale(new Vector3(pulse, pulse, 1f));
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
            raceHud?.Release();
            raceHud = new RaceHud();
            hud.Add(raceHud.Frame);
            bombHud = new BombHud();
            hud.Add(bombHud.Vignette);
            worldLabels = new WorldLabels();
            hud.Add(worldLabels);
            arrows = new HudArrows();
            hud.Add(arrows);
            signs = new HudSigns();
            hud.Add(signs);
            carRing = new HudCarRing();
            hud.Add(carRing);

            var topLeft = With(new VisualElement(), "hud-left");
            personalPlate = new HudPersonalPlate();
            topLeft.Add(personalPlate);
            lapTimes = new HudLapTimes();
            topLeft.Add(lapTimes);
            tower = new HudTower();
            topLeft.Add(tower);
            hud.Add(topLeft);
            matchStrip = new HudMatchStrip();
            hud.Add(matchStrip);

            hudTop = With(new VisualElement(), "hud-top");
            hudTitle = Text("", "hud-text", "hud-title");
            hudStatus = Text("", "hud-text", "hud-status");
            hudTop.Add(hudTitle);
            // right under the clock, so that lines coming and going below never move it
            mineRadar = new MineRadar();
            hudTop.Add(mineRadar);
            // hudStatus is only for modes not moved to HUD data yet
            header = new HudHeader();
            hudTop.Add(header);
            hudTop.Add(lapTimes.Sign);
            hudTop.Add(raceHud.Lamp);
            pointsHud = new PointsHud();
            hudTop.Add(pointsHud.Strip);
            hudTop.Add(hudStatus);
            twistChip = Text("", "twist-chip");
            matchStrip.Hold(twistChip);
            hud.Add(hudTop);

            startShow = new Hud.HudStartShow();
            hud.Add(startShow);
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
            turnBack = new HudTurnBack();
            hudCenter.Add(turnBack);
            Show(turnBack, false);
            centerEvents = new HudCenter();
            hudCenter.Add(centerEvents);
            hud.Add(hudCenter);
            modeCard = new ModeCard();
            hud.Add(modeCard);
            roundShow?.Release();
            roundShow = new RoundShow();
            hud.Add(roundShow);
            votePanel = new VotePanel();
            hud.Add(votePanel);
            feed = new MatchFeed();
            hud.Add(feed);
            scoreTable = new HudScoreTable();
            hud.Add(scoreTable);

            // a new mini game's goal and keys as a lower third into the round's start
            howTo = With(new VisualElement(), "how-to", "anim-in");
            howToTitle = Text("", "how-to-title");
            howToText = Text("", "how-to-text");
            howToKeys = new GlyphText();
            howToKeys.AddToClassList("how-to-keys");
            var howToHead = With(Row(Loc.Bind(Text("", "how-to-caption"), "ui.howto.caption"), howToTitle), "how-to-head");
            howTo.Add(howToHead);
            howTo.Add(howToText);
            howTo.Add(howToKeys);
            Show(howTo, false);
            hud.Add(howTo);

            Modes.Hud.HudEvents.Raised -= OnHudEvent;
            Modes.Hud.HudEvents.Raised += OnHudEvent;

            miniMap = new MiniMap();
            hud.Add(miniMap);
            var bottom = hudBottom = With(new VisualElement(), "hud-bottom");
            // on top of the column, which grows upwards: it moves nothing when it comes and goes
            bustGauge = new BustGauge();
            bottom.Add(bustGauge);
            aimBar = new HudAimBar();
            bottom.Add(aimBar);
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
            var dial = With(new VisualElement(), "speedo-dial");
            gauge = new Hud.HudGauge();
            dial.Add(gauge);
            nitroBottle = new Hud.HudNitroBottle();
            speedo.Add(nitroBottle);
            dial.Add(speed);
            dial.Add(Loc.Bind(Text("", "hud-text", "speed-unit"), "unit.kmh.short"));
            speedo.Add(dial);
            boostText = Text("", "hud-text", "boost-text");
            speedo.Add(boostText);

            // night hunt hiders' exhaust tank, like the boost bar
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

            // one loading screen for map loads and room joins
            loadingPanel = With(new VisualElement(), "loading-panel");
            loadingTrack = With(new LoadingTrack(), "loading-track");
            loadingTitle = Text("", "loading-title");
            loadingCancel = Loc.Bind(Btn("", () => SessionManager.Instance.LeaveRoom(), "loading-cancel"), "ui.loading.cancel");
            loadingPanel.Add(loadingTrack);
            // map change: every car on a road, by load progress
            loadingRace = With(new LoadingRace(), "loading-race");
            loadingPanel.Add(loadingRace);
            loadingPanel.Add(loadingTitle);
            loadingPanel.Add(loadingCancel);
            // match load: a screen of its own over all that
            BuildLoadingStage(loadingPanel);
            Show(loadingPanel, false);
            root.Add(loadingPanel);
        }

        // bots load with the host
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

        /// <summary>The share of each second a countdown number takes to slam in.</summary>
        const float CountSlam = 0.13f;
        bool countLanded;

        // the middle of the countdown number, in the start show's space
        Vector2 CountdownPoint() => startShow.WorldToLocal(countdown.worldBound.center);

        void RefreshHud()
        {
            var gm = GameManager.Instance;
            bool inMatch = view == View.Match && gm;
            var state = inMatch ? gm.State : GameState.Lobby;

            HudDemo.Poll();
            SetPlain(inMatch && gm.Mode && gm.Mode.PlainHud);
            RefreshShow(gm, inMatch, state);

            if (!offlineCar && view == View.Main && Time.unscaledTime >= nextOfflineCarLook)
            {
                nextOfflineCarLook = Time.unscaledTime + 0.5f;
                var driver = FindAnyObjectByType<LocalCarDriver>();
                if (driver) offlineCar = driver.GetComponent<CarController>();
            }
            CarController myCar = NetworkPlayer.Local ? NetworkPlayer.Local.Car
                : offlineCar && offlineCar.isActiveAndEnabled ? offlineCar : null;
            bool speedoShown = myCar && myCar.IsInWorld && view != View.Connecting && !(view is View.Room or View.Main && menuOpen) && !dynoHud.Shown;
            Show(speedo, speedoShown);
            if (myCar)
            {
                int kmh = Mathf.RoundToInt(Mathf.Abs(myCar.ForwardSpeed) * 3.6f);
                if (kmh != shownSpeed)
                {
                    shownSpeed = kmh;
                    SetText(speed, kmh.ToString());
                }
                // the car's own tank where this machine drives it (the network's copy comes in twenty steps, and the glass
                // would fill in jumps)
                float boost = myCar.SimulatedHere || !NetworkPlayer.Local ? myCar.BoostNormalized : NetworkPlayer.Local.BoostNormalized;
                float wait = myCar.BoostEmptyFor;
                // the dial runs a third past the car's own top speed: the nitro takes it into the red
                gauge.Drive(Mathf.Abs(myCar.ForwardSpeed) / Mathf.Max(1f, myCar.TopSpeed * 1.3f));
                bool burning = myCar.IsBoosting && myCar.IsInWorld;
                nitroBottle.Drive(boost, burning, wait > 0f && boost <= 0.001f);
                speedo.EnableInClassList("speedo--boosting", burning);
                var localVelocity = myCar.transform.InverseTransformDirection(myCar.Velocity);
                nitroBottle.Feel(new Vector2(localVelocity.x, localVelocity.z));
                if (boost < 0.95f) boostFlashArmed = true;
                else if (boost >= 0.999f && boostFlashArmed)
                {
                    boostFlashArmed = false;
                    nitroBottle.Flash();
                    SoundBank.Play2D(SoundBank.UiBoostReady, 0.45f);
                }
                bool muffle = myCar.MuffleAllowed;
                Show(muffleRow, muffle);
                if (muffle)
                {
                    float tank = myCar.MuffleNormalized;
                    SmoothBar.Width(muffleFill, tank);
                    muffleFill.EnableInClassList("bar-fill--muffle-on", myCar.IsMuffled);
                    muffleText.EnableInClassList("muffle-text--empty", tank <= 0.01f);
                    SetText(muffleText, Loc.T(myCar.IsMuffled ? "ui.muffle.on" : tank <= 0.01f ? "ui.muffle.empty" : "ui.muffle.ready", ("a", 40)));
                }
                int refill = wait > 0f ? Mathf.CeilToInt(wait) : 0;
                if (refill != shownRefill)
                {
                    shownRefill = refill;
                    SetText(boostText, refill > 0 ? Loc.T("ui.boost.refill", ("a", refill)) : string.Empty);
                }
                Show(boostText, wait > 0f && !plainHud);
            }
            RefreshCarRing(gm, inMatch && state == GameState.Playing, myCar);

            bool loading = inMatch && state == GameState.Loading;
            bool joining = view is View.Connecting or View.Syncing;
            // In the room with its park not here yet (opening the room, back from a match).
            bool park = view == View.Room && gm && gm.LobbyLoading;
            Show(loadingPanel, loading || joining || park);
            int dot = (int)(Time.unscaledTime * 2f) % 3;
            if (loading) SetText(loadingTitle, string.Empty);
            else if (joining)
            {
                var session = SessionManager.Instance;
                string status = view == View.Syncing ? Loc.T("ui.loading.syncing") : session && !string.IsNullOrEmpty(session.StatusMessage)
                    ? session.StatusMessage.TrimEnd('.', '…') : Loc.T("ui.loading.connecting");
                SetText(loadingTitle, status + Dots[dot]);
            }
            else if (park)
            {
                SetText(loadingTitle, Loc.T("ui.loading.room") + Dots[dot]);
            }
            Show(loadingTitle, !string.IsNullOrEmpty(loadingTitle.text));
            Show(loadingCancel, joining);
            bool race = park && gm;
            Show(loadingRace, race);
            Show(loadingTrack, !race && !loading);
            if (race) RefreshLoadingRace(gm);
            RefreshLoadingStage(gm, loading);

            bool zones = inMatch && !loading && state != GameState.MatchEnd;
            // the room's circuit: laps and the board, out of the way of the open panel
            var circuit = view == View.Room && !menuOpen && !park ? Modes.LapCircuit.Active : null;
            Show(tower, zones || circuit && circuit.HasTimes);
            // the lobby's card has the left corner
            tower.parent.EnableInClassList("hud-left--room", view == View.Room);
            Show(matchStrip, zones);
            if (zones) matchStrip.Refresh(gm);
            // Tab held, not while typing or over a menu
            bool table = zones && !menuOpen && !CarInput.Blocked
                && (Controls.KeyBindings.IsPressed("Table") || Controls.PadInput.SelectHeld);
            Show(scoreTable, table);
            // on a narrow screen the table lies over the list, which says the same
            hud.EnableInClassList("hud--table", table);
            if (table) scoreTable.Refresh(gm, tower.Entries);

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
                if (gm.Mode.Endless && state == GameState.Playing) t = Mathf.Max(0, Mathf.FloorToInt(gm.Mode.FullTime) - t);
                int clock = state == GameState.Playing ? t : -1;
                if (clock != shownClock || gm.Mode != shownClockMode)
                {
                    shownClock = clock;
                    shownClockMode = gm.Mode;
                    bool named = !plainHud || clock < 0 || playingSince < 0f || Time.unscaledTime - playingSince < NameFor;
                    SetText(hudTitle, clock < 0 ? gm.Mode.DisplayName : named ? $"{gm.Mode.DisplayName}   {t / 60}:{t % 60:00}" : $"{t / 60}:{t % 60:00}");
                }
                bool hurry = !gm.Mode.Endless && state == GameState.Playing && t <= 10 && t > 0;
                hudTitle.EnableInClassList("hud-title--hurry", hurry);
                if (hurry && t != lastTimerSecond)
                {
                    Flash(hudTitle, "hud-title--beat", 110);
                    SoundBank.Play2D(SoundBank.BombTick, t <= 3 ? 0.7f : 0.45f);
                }
                lastTimerSecond = hurry ? t : -1;
                bool legacy = gm.Mode.HudLayout == HudArchetype.Legacy;
                if (Time.unscaledTime >= nextModeLines || state != GameState.Playing)
                    SetText(hudStatus, state == GameState.Countdown ? plainHud ? string.Empty : ModeIntro.Goal(gm.Mode)
                        : legacy ? WithoutClock(gm.ModeStatus, t) : string.Empty);
                Show(hudStatus, !string.IsNullOrEmpty(hudStatus.text));
                Show(header, state == GameState.Playing);
            }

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
                bool landed = false;
                if (number != shownCountdown)
                {
                    shownCountdown = number;
                    SetText(countdown, number.ToString());
                    countdown.style.fontSize = StyleKeyword.Null;
                    // white, yellow, red-orange as it counts down
                    countdown.style.color = number <= 1 ? CountHot : number == 2 ? CountWarm : Color.white;
                    countLanded = false;
                }
                // slams in too big, springs back; harder for later numbers, gives way before the next
                float into = 1f - (left - Mathf.Floor(left));
                float size = number <= 1 ? 1.22f : number == 2 ? 1.1f : 1f;
                float from = 2.1f + 0.3f * (3 - Mathf.Clamp(number, 1, 3));
                float scale;
                if (into < CountSlam)
                {
                    float k = into / CountSlam;
                    scale = Mathf.Lerp(from, 0.9f, k * k);
                }
                else
                {
                    if (!countLanded) landed = countLanded = true;
                    float k = Mathf.Clamp01((into - CountSlam) / 0.14f);
                    scale = Mathf.Lerp(0.9f, 1f, 1f - (1f - k) * (1f - k));
                }
                float leaving = Mathf.Clamp01((into - 0.82f) / 0.18f);
                scale *= size * (1f - 0.12f * leaving);
                countdown.style.scale = new Scale(new Vector3(scale, scale, 1f));
                countdown.style.opacity = Mathf.Clamp01(into / (CountSlam * 0.6f)) * (1f - 0.75f * leaving);
                if (landed && number is >= 1 and <= 3) startShow.Ring(CountdownPoint(), number <= 1 ? CountHot : number == 2 ? CountWarm : Color.white);
            }
            else if (goShowing)
            {
                if (shownCountdown != 0)
                {
                    shownCountdown = 0;
                    SetText(countdown, Loc.T("hud.go"));
                    countdown.style.color = CountGo;
                    countdown.style.fontSize = 150f;
                    startShow.GoNow(CountdownPoint());
                }
                float t = goAge / GoSeconds;
                // bursts out big and settles with a bounce
                float settle = Mathf.Clamp01(t / 0.22f);
                float scale = Mathf.Lerp(1.9f, 1f, 1f - (1f - settle) * (1f - settle)) + 0.08f * Mathf.Sin(settle * Mathf.PI);
                countdown.style.scale = new Scale(new Vector3(scale, scale, 1f));
                countdown.style.opacity = Mathf.Clamp01((1f - t) / 0.35f);
            }
            else if (shownCountdown == 0) shownCountdown = -1;
            startShow.Tick();
            RefreshTwist(gm, inMatch, state, card);

            bool roundEnd = inMatch && state == GameState.RoundEnd;
            if (roundEnd || !(inMatch && state == GameState.Playing))
            {
                Show(announce, false);
                Show(subAnnounce, false);
            }
            else if (centerEvents.Busy)
            {
                Show(announce, false);
                Show(subAnnounce, false);
            }
            else if (NetworkPlayer.Local && Time.unscaledTime >= nextModeLines)
            {
                string main, sub;
                if (gm.Mode.HudLayout == HudArchetype.Legacy) (main, sub) = gm.Mode.CenterText(NetworkPlayer.Local);
                else
                {
                    var (bigText, smallText) = gm.Mode.HudCenter(NetworkPlayer.Local);
                    if (plainHud) PlainCenter(ref bigText, ref smallText);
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
                resultsSignature = null;
                resultsRowsRolled = false;
            }

            // out of the round: back the car being watched (every frame, a press lasts one)
            if (inMatch && gm.BetsOpen && !menuOpen && !CarInput.Blocked)
            {
                if (Controls.KeyBindings.WasPressed("Bet"))
                {
                    var backed = BetTarget();
                    if (gm.CanBet(backed)) gm.PlaceBet(backed);
                }
                // the stake, until the bet is down
                if (!gm.LocalBet && Controls.KeyBindings.WasPressed("BetStake"))
                {
                    GameManager.NextStake();
                    SoundBank.PlayUi(SoundBank.UiClick, 0.4f);
                    nextModeLines = 0f;
                }
            }

            // modes build new strings on every call, so poll at 10 Hz
            if (Time.unscaledTime >= nextModeLines)
            {
                nextModeLines = Time.unscaledTime + 0.1f;
                var local = NetworkPlayer.Local;
                bool playingNow = inMatch && state == GameState.Playing && local;
                if (zones) tower.Refresh(gm);
                else if (circuit) tower.Refresh(circuit);
                lapTimes.Refresh(playingNow ? gm.Mode : null, circuit, local);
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
                if (drone && drone.Flying && inMatch && drone.Target)
                {
                    string who = drone.Target ? drone.Target.DisplayName : Loc.T("ui.spectate.waiting");
                    mine = drone.ReadyIn > 0f ? Loc.T("ui.drone.follow.wait", ("player", who), ("b", Mathf.CeilToInt(drone.ReadyIn)))
                        : Loc.T("ui.drone.follow.ready", ("player", who));
                }
                else if (drone && drone.Flying && inMatch)
                {
                    string what = Modes.ChaosDrone.KindName(gm.Mode.Chaos);
                    mine = drone.ReadyIn > 0f ? Loc.T("ui.drone.wait", ("a", what), ("b", Mathf.CeilToInt(drone.ReadyIn))) : Loc.T("ui.drone.ready", ("a", what));
                }
                if (inMatch && gm.BetsOpen && watching)
                {
                    var target = BetTarget();
                    string bet = gm.LocalBet ? Loc.T("ui.bet.placed", ("player", gm.LocalBet.DisplayName), ("s", gm.LocalBetStake),
                            ("o", Loc.Number(gm.LocalBetOdds, 1)), ("w", GameManager.Winnings(gm.LocalBetStake, gm.LocalBetOdds)))
                        : gm.CanBet(target) ? BetPrompt(gm, target)
                        : !GameManager.CanAffordBet && target && target.IsInWorld ? Loc.T("ui.bet.broke")
                        : string.Empty;
                    if (bet.Length > 0) mine = string.IsNullOrEmpty(mine) ? bet : mine + "\n" + bet;
                }
                watchLine = plainHud && watching && playingNow ? WatchLine(gm, drone, chaseCamera ? chaseCamera.SpectatedPlayer : null) : null;
                droneKeys = watchLine != null && drone && drone.Flying && HudTeach.Words("drone.keys");
                if (watchLine != null) mine = null;
                SetText(personal, mine);
                Show(personal, !string.IsNullOrEmpty(mine));
            }

            // rebuilt only when the inputs change; hints use action names, not keys
            bool flying = Modes.ChaosDrone.Instance && Modes.ChaosDrone.Instance.Flying;
            bool riding = flying && Modes.ChaosDrone.Instance.Target;
            var inputs = (view, menuOpen, inMatch, chaseCamera ? chaseCamera.ModeName : null, chaseCamera && chaseCamera.IsSpectating, flying, riding,
                quiet: plainHud && !teaching, watchLine, droneKeys);
            if (inputs == helpInputs && helpLanguage == Loc.Language) return;
            helpInputs = inputs;
            helpLanguage = Loc.Language;
            string help = view switch
            {
                View.Main when !menuOpen => HintText("ui.help.free"),
                View.Room when !menuOpen => HintText("ui.help.room"),
                _ => string.Empty,
            };
            // the plain HUD: only in a first round, or while watching
            if (!menuOpen && chaseCamera && (inMatch || help.Length > 0) && !(inputs.quiet && !chaseCamera.IsSpectating))
                help += (help.Length > 0 ? "\n" : "") + HintText(inMatch ? "ui.help.camera.match" : "ui.help.camera").Replace("{camera}", chaseCamera.ModeName)
                    + (chaseCamera.IsSpectating ? "   ·   " + HintText("ui.help.spectate") : "");
            if (!menuOpen && flying) help = HintText(riding ? "ui.help.drone.follow" : "ui.help.drone");
            hint.EnableInClassList("hud-hint--watch", watchLine != null);
            if (watchLine != null) help = !menuOpen && droneKeys ? watchLine + "\n" + help : watchLine;
            hint.Template = help;
            Show(hint, help.Length > 0);
        }

        string helpLanguage, watchLine;
        bool droneKeys;

        // the car on screen while out: the one spectated, or the one the drone rides with
        NetworkPlayer BetTarget()
        {
            if (chaseCamera && chaseCamera.SpectatedPlayer) return chaseCamera.SpectatedPlayer;
            var drone = Modes.ChaosDrone.Instance;
            return drone && drone.Flying ? drone.Target : null;
        }

        static string BetPrompt(GameManager gm, NetworkPlayer target)
        {
            int stake = GameManager.LocalStake;
            float odds = gm.OddsFor(target);
            return Loc.T("ui.bet.prompt", ("player", target.DisplayName), ("o", Loc.Number(odds, 1)), ("s", stake),
                ("w", GameManager.Winnings(stake, odds)));
        }

        // keeps {Action} placeholders for the glyphs, Loc would flatten them to labels
        static string HintText(string key, params (string name, object value)[] args)
        {
            var hook = Loc.ActionText;
            Loc.ActionText = null;
            try
            {
                return args.Length > 0 ? Loc.T(key, args) : Loc.T(key);
            }
            finally
            {
                Loc.ActionText = hook;
            }
        }

        // drops a trailing "N sn" within a second of the clock, the title already shows it
        static readonly string[] StatusSeparator = { "   ·   " };

        static string WithoutClock(string status, int secondsLeft)
        {
            string unit = Loc.T("unit.seconds", ("v", string.Empty));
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

        // slots and arrows, or the F9 demo's
        void RefreshSharedPieces(GameManager gm, bool playing, bool demo)
        {
            var local = NetworkPlayer.Local;
            bool watching = (chaseCamera && chaseCamera.IsSpectating) || (Modes.ChaosDrone.Instance && Modes.ChaosDrone.Instance.Flying);

            slotData.Clear();
            arrowTargets.Clear();
            if (demo)
            {
                HudDemo.FillSlots(slotData);
                var car = local ? local.Car : offlineCar;
                if (car) HudDemo.FillArrows(car.transform.position, arrowTargets);
            }
            else if (playing && gm && gm.Mode)
            {
                if (!watching)
                {
                    gm.Mode.FillHudSlots(local, slotData);
                    gm.Mode.FillHudArrows(local, arrowTargets);
                }
            }
            slots.Refresh(slotData);
        }

        void OnHudEvent(Modes.Hud.HudEvent e)
        {
            if (e.Place == Modes.Hud.HudEventPlace.Center)
            {
                if (plainHud)
                {
                    e.Text = HudSay.Center(e.Text);
                    e.Sub = e.Text.IsEmpty ? default : HudSay.CenterSub(e.Sub);
                }
                centerEvents?.Push(e.Text, e.Sub);
            }
            else if (e.Place == Modes.Hud.HudEventPlace.Popup) popups?.Push(e.Text, e.Tone);
            else feed?.Push(e);
        }

        void RefreshShow(GameManager gm, bool inMatch, GameState state)
        {
            bool loadingScreen = view is View.Connecting or View.Syncing || inMatch && state == GameState.Loading;
            worldLabels.Refresh(!loadingScreen && (view == View.Room || inMatch && state != GameState.MatchEnd) && !(view == View.Main), view == View.Room);
            podiumNames.Refresh(inMatch && state == GameState.MatchEnd, PodiumStage.HoldsResults, PodiumEye);
            roundShow.Refresh(gm, inMatch);
            votePanel.Refresh(gm, inMatch);
            feed.Tick();
            feed.Link.Refresh(!loadingScreen && (view == View.Room || inMatch));
            centerEvents.Tick();
            if (HudDemo.Active) HudDemo.Tick(centerEvents, feed);
            popups.Tick();
            pointsHud.Refresh(inMatch && state == GameState.Playing && gm ? gm.Mode : null);
            bombHud.Refresh(inMatch && state == GameState.Playing && gm ? gm.Mode : null, NetworkPlayer.Local);
            dynoHud.Refresh(inMatch && state == GameState.Playing && gm ? gm.Mode : null);
            mineRadar.Refresh(inMatch && state == GameState.Playing && gm ? gm.Mode : null, NetworkPlayer.Local);
            miniMap.Refresh(inMatch && state is GameState.Playing or GameState.Countdown && gm ? gm.Mode : null, NetworkPlayer.Local, chaseCamera ? chaseCamera.SpectatedPlayer : null);
            bustGauge.Refresh(inMatch && state == GameState.Playing && gm && !plainHud ? gm.Mode : null, NetworkPlayer.Local);
            // the bottom middle's lines wrap short of the map
            float sideRoom = miniMap.Shown ? MiniMap.SideRoom : 0f;
            if (hudBottom.style.marginLeft != sideRoom) hudBottom.style.marginLeft = hudBottom.style.marginRight = sideRoom;
            if (!inMatch && !HudDemo.Active)
            {
                centerEvents.Clear();
                popups.Clear();
            }
            var arrowCar = NetworkPlayer.Local ? NetworkPlayer.Local.Car : offlineCar;
            bool showArrows = arrowTargets.Count > 0 && !(menuOpen && view != View.Match) && !loadingScreen;
            Show(arrows, showArrows);
            if (showArrows) arrows.Refresh(arrowTargets, Camera.main, arrowCar ? arrowCar.transform.position : Vector3.zero);
            Show(feed, view == View.Room || inMatch);
            feed.EnableInClassList("match-feed--room", view == View.Room && menuOpen);

            // out for over 0.8 s (not a reset's blink): reported to the feed once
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

            // rules of a new mini game for the first 14 s
            bool playing = inMatch && state == GameState.Playing && gm.Mode;
            if (playing && playingSince < 0f) playingSince = Time.unscaledTime;
            if (!playing) playingSince = -1f;
            bool teach = playing && ModeIntro.IsNew(gm.Mode) && Time.unscaledTime - playingSince < 14f;
            if (teach)
            {
                SetText(howToTitle, gm.Mode.DisplayName);
                SetText(howToText, ModeIntro.Goal(gm.Mode));
                howToKeys.Key = ModeIntro.KeysKey(gm.Mode);
                Show(howToKeys, !howToKeys.IsEmpty);
            }
            else if (playing && ModeIntro.IsNew(gm.Mode)) ModeIntro.MarkSeen(gm.Mode);
            if (inMatch && state == GameState.RoundEnd && gm.Mode) ModeIntro.MarkSeen(gm.Mode);
            teaching = teach;
            // told by the loading screen and the mode card already
            Show(howTo, teach && !menuOpen && !plainHud);
            hudCenter.EnableInClassList("hud-center--lowered", mineRadar.Shown);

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
            // the screen streaks at speed, whether boosting or not: from under half the car's own top speed, full at the top
            // (a fixed 122..245 km/h was more than most cars ever reach, so it hardly showed)
            bool driving = car && car.IsInWorld && !(menuOpen && view is View.Main or View.Match);
            float top = driving ? car.TopSpeed * (car.Sim != null ? 1.48f : 1f) : 0f;
            CarParty.Fx.ScreenFeel.Drive(top > 1f ? Mathf.InverseLerp(top * 0.45f, top, Mathf.Abs(car.ForwardSpeed)) : 0f, boosting);
            // and the sound thins a little while the nitro burns
            // (felt from the press, not only once the car is fast)
            CarParty.Audio.BoostHearing.Drive(driving && car.IsBoosting ? Mathf.Max(boosting, 0.6f) : 0f);
        }

        // shoves and nudges (sumo, derby) show nothing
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
