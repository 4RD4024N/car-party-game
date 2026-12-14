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
        void BuildChat()
        {
            chatPanel = With(new VisualElement(), "chat-panel");
            chatList = With(new ScrollView(ScrollViewMode.Vertical), "chat-list");
            chatList.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            chatPanel.Add(chatList);
            chatInput = With(new TextField { maxLength = RoomChat.MaxLength }, "chat-input");
            chatInput.textEdition.placeholder = Loc.T("ui.chat.placeholder");
            Loc.Changed += () => chatInput.textEdition.placeholder = Loc.T("ui.chat.placeholder");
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

        /// <summary>Enter shows the chat and puts the cursor in it; it is hidden again as soon as it loses the cursor.</summary>
        void OpenChat()
        {
            chatOpenedFrame = Time.frameCount;
            Show(chatPanel, true);
            chatInput.schedule.Execute(() => chatInput.Focus());
        }

        void RefreshChat()
        {
            bool open = view == View.Room && (ChatFocused || Time.frameCount - chatOpenedFrame < 5);
            Show(chatPanel, open);
            chatPanel.style.opacity = GameSettings.ChatOpacity;
            // above the room's bottom bar while the room menu is open
            chatPanel.EnableInClassList("chat-panel--raised", menuOpen);
            if (!chatDirty || view != View.Room) return;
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
            chatList.schedule.Execute(() => chatList.scrollOffset = new Vector2(0f, float.MaxValue));
        }
    }
}
