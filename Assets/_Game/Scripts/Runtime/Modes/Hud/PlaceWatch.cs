namespace CarParty.Modes.Hud
{
    /// <summary>One car's place in the standings: which way it just moved. Two cars side by side trade places every few frames; only a place that holds counts.</summary>
    public struct PlaceWatch
    {
        public const float Hold = 0.3f, ShownFor = 2f;

        int settled, pending, of, way;
        float since, until;

        /// <summary>Every frame: 1 just gained a place, -1 just lost one, 0 neither. Somebody leaving the list is not a pass.</summary>
        public int Step(int place, int cars, float now)
        {
            if (settled == 0 || cars != of)
            {
                settled = pending = place;
                of = cars;
                until = 0f;
                return 0;
            }
            if (place != pending)
            {
                pending = place;
                since = now;
            }
            if (place != settled && now - since >= Hold)
            {
                way = place < settled ? 1 : -1;
                settled = place;
                until = now + ShownFor;
            }
            // changed again and not settled yet: the old mark would point the wrong way
            return now < until && place == settled ? way : 0;
        }
    }
}
