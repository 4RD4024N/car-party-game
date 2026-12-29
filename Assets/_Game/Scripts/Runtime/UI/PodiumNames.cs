using System;
using System.Collections.Generic;
using CarParty.Localization;
using UnityEngine;
using UnityEngine.UIElements;
using static CarParty.UI.Hud.HudFormat;

namespace CarParty.UI
{
    /// <summary>The names over the podium's cars: the same strips as over the cars in a round, with the points rolling up and the match titles under them.</summary>
    public sealed class PodiumNames : VisualElement
    {
        /// <summary>One car of the ceremony as its plate shows it.</summary>
        public struct Entry
        {
            public Vector3 At;
            public string Name, Titles;
            public Color Color;
            /// <summary>1 to 3 on the steps, 0 on the floor.</summary>
            public int Place;
            public int Points;
            /// <summary>0 not in yet, 1 in place; over 1 while it bounces in.</summary>
            public float Size;
        }

        sealed class Plate
        {
            public VisualElement Root;
            public Label Name, Points, Titles;
        }

        /// <summary>World point to panel point; false when it is behind the camera.</summary>
        public delegate bool Eye(Vector3 world, out Vector2 at);

        readonly List<Plate> plates = new();
        readonly List<Entry> entries = new();

        public PodiumNames()
        {
            AddToClassList("cp-layer");
            pickingMode = PickingMode.Ignore;
        }

        /// <param name="points">Off once the results table is beside them and says the same.</param>
        public void Refresh(bool show, bool points, Eye eye)
        {
            entries.Clear();
            if (show) PodiumStage.FillNames(entries);
            Show(this, entries.Count > 0);
            while (plates.Count < entries.Count) plates.Add(Build());
            for (int i = 0; i < plates.Count; i++)
            {
                Vector2 at = default;
                bool visible = i < entries.Count && entries[i].Size > 0f && eye(entries[i].At, out at);
                Show(plates[i].Root, visible);
                if (!visible) continue;
                Dress(plates[i], entries[i], at);
                Show(plates[i].Points, points);
                plates[i].Root.EnableInClassList("podium-plate--bare", !points);
            }
        }

        Plate Build()
        {
            var plate = new Plate { Root = Make(new VisualElement(), "podium-plate"), Name = NewLabel("podium-name"), Points = NewLabel("podium-points"), Titles = NewLabel("podium-titles") };
            plate.Name.enableRichText = false;
            var row = Make(new VisualElement(), "podium-row");
            row.Add(plate.Name);
            row.Add(plate.Points);
            plate.Root.Add(row);
            plate.Root.Add(plate.Titles);
            Add(plate.Root);
            return plate;
        }

        static void Dress(Plate plate, in Entry entry, Vector2 at)
        {
            plate.Root.style.left = at.x;
            plate.Root.style.top = at.y;
            plate.Root.style.scale = new Scale(new Vector3(entry.Size, entry.Size, 1f));
            plate.Root.EnableInClassList("podium-plate--first", entry.Place == 1);
            plate.Root.EnableInClassList("podium-plate--floor", entry.Place == 0);
            plate.Name.parent.style.borderLeftColor = entry.Color;
            Set(plate.Name, entry.Name);
            Set(plate.Points, Loc.Plural("ui.podium.points", entry.Points));
            Set(plate.Titles, entry.Titles);
            Show(plate.Titles, !string.IsNullOrEmpty(entry.Titles));
        }
    }
}
