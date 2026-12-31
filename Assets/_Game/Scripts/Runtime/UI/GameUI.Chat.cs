using System;
using System.Collections.Generic;
using System.Linq;
using CarParty.Audio;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Localization;
using CarParty.Networking;
using CarParty.Players;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UIElements;

namespace CarParty.UI
{
    public partial class GameUI
    {
        // let go of in OnDestroy: the event would keep the whole old interface in memory
        void OnPlaceholderLanguage()
        {
            if (chatInput != null) chatInput.textEdition.placeholder = Loc.T("ui.chat.placeholder");
            if (modeSearch != null) modeSearch.textEdition.placeholder = Loc.T("room.modes.search");
        }

        void BuildChat()
        {
            chatPanel = With(new VisualElement(), "chat-panel");
            chatList = With(new ScrollView(ScrollViewMode.Vertical), "chat-list");
            chatList.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            chatPanel.Add(chatList);
            chatInput = With(new TextField { maxLength = RoomChat.MaxLength }, "chat-input");
            chatInput.textEdition.placeholder = Loc.T("ui.chat.placeholder");
            Loc.Changed -= OnPlaceholderLanguage;
            Loc.Changed += OnPlaceholderLanguage;
            chatInput.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode is not (KeyCode.Return or KeyCode.KeypadEnter)) return;
                if (NetworkPlayer.Local) NetworkPlayer.Local.SendChat(chatInput.value);
                chatInput.value = string.Empty;
                CloseChat();
                e.StopPropagation();
            }, TrickleDown.TrickleDown);
            chatPanel.Add(chatInput);
            root.Add(chatPanel);
        }

        bool ChatFocused
        {
            get
            {
                var focused = chatInput?.panel?.focusController?.focusedElement as VisualElement;
                return focused != null && (focused == chatInput || chatInput.Contains(focused));
            }
        }

        void CloseChat()
        {
            chatInput.Blur();
            chatClosedFrame = Time.frameCount;
        }

        int chatOpenedFrame = -10;

        // a line from anyone shows the chat this long (s), fading over its last part
        const float ChatPeekSeconds = 7f, ChatPeekFade = 0.4f;
        bool chatPeeking;

        /// <summary>Enter shows the chat and puts the cursor in it; once it loses the cursor it goes, after the last line's own time.</summary>
        void OpenChat()
        {
            chatOpenedFrame = Time.frameCount;
            Show(chatPanel, true);
            Show(chatInput, true);
            chatInput.schedule.Execute(() => chatInput.Focus());
        }

        void RefreshChat()
        {
            bool open = view == View.Room && (ChatFocused || Time.frameCount - chatOpenedFrame < 5);
            float left = RoomChat.SaidAt + ChatPeekSeconds - Time.unscaledTime;
            bool peek = view == View.Room && !open && left > 0f;
            Show(chatPanel, open || peek);
            // only to read: no box to type in
            Show(chatInput, !peek);
            chatPanel.style.opacity = GameSettings.ChatOpacity * (peek ? Mathf.Clamp01(left / ChatPeekFade) : 1f);
            bool turned = peek != chatPeeking;
            chatPeeking = peek;
            // above the room's bottom bar while the room menu is open
            chatPanel.EnableInClassList("chat-panel--raised", menuOpen);
            // under a page of the room, beside its button
            chatPanel.EnableInClassList("chat-panel--page", menuOpen && view == View.Room && RoomPageOpen);
            chatPanel.EnableInClassList("chat-panel--editor", RoomEditorOpen);
            chatPanel.EnableInClassList("chat-panel--peek", peek);
            if (!chatDirty || view != View.Room)
            {
                if (turned) PickChat(!peek);
                return;
            }
            chatDirty = false;
            chatList.Clear();
            foreach (var line in RoomChat.Lines)
            {
                if (line.IsNotice)
                {
                    var notice = Text(line.Text, "chat-text", "chat-notice");
                    notice.style.color = line.Color;
                    chatList.Add(With(Row(notice), "chat-line"));
                    continue;
                }
                var name = Text(line.Name + ":", "chat-name");
                name.style.color = line.Color;
                name.enableRichText = false;
                var said = Text(line.Text, "chat-text");
                said.enableRichText = false; // players' text must not be markup
                chatList.Add(With(Row(name, said), "chat-line"));
            }
            PickChat(!peek);
            chatList.schedule.Execute(() => chatList.scrollOffset = new Vector2(0f, float.MaxValue));
        }

        // while it only shows a line, clicks go through it to whatever is under it
        void PickChat(bool on) => chatPanel.Query<VisualElement>().ForEach(e => e.pickingMode = on ? PickingMode.Position : PickingMode.Ignore);
    }
}
