// windows with rooms behind them, for CarParty/Building Facade (the building kit's walls).
// Behind a pane a room is traced (floor, ceiling, walls, something standing in it). Who is at home is decided room by
// room, with dark and busy storeys and a lit staircase; more lights come on as the map's sun gets weaker.
// Include after RaceShared.hlsl
#ifndef CARPARTY_WINDOW_ROOMS_INCLUDED
#define CARPARTY_WINDOW_ROOMS_INCLUDED

struct RoomStyle
{
    float depth;                // m
    float office;               // storeys lit together, strip lights; 0 a home
    float blinds, litDay, litNight, glow, mirror;
    float frameWidth;           // m
    float2 panes;               // glazing bars: panes across and up
    half3 warm, cool, glass, frame;
};

struct WindowPane
{
    float2 at;                  // m from the window's middle, where the view meets the glass
    float2 open;                // half its size (m)
    float2 id;                  // this window
    float2 room;                // the room behind it (some share one)
    float2 seed;                // this face of this building
    float3 box;                 // the room (m): across, up, deep
    float2 from;                // `at` in the room: from its left wall and its floor (m)
    float bay;                  // m between windows, for how far off they blur together
};

// 0 in daylight, 1 at night: read off the map's sun, so nothing has to tell the buildings the hour
float WindowNight()
{
    return 1.0 - smoothstep(0.55, 1.05, dot(_MainLightColor.rgb, float3(0.3, 0.55, 0.15)));
}

// a room's light: colour times brightness, 0 when nobody is in
half3 RoomLight(float2 room, float2 seed, RoomStyle style, float night, float blur, out half lit)
{
    float2 key = room + seed * 1.37;
    float who = MapHash21(key + 3.7);
    // a few rooms change their mind now and then
    float restless = step(0.9, MapHash21(key + 41.3));
    who = lerp(who, MapHash21(key + floor(_Time.y / 23.0 + who * 9.0) * 0.71), restless);

    float storey = MapHash21(float2(room.y, seed.x + seed.y * 0.31) + 11.9);
    float building = lerp(0.75, 1.25, MapHash21(seed * 0.53 + 5.1));
    float share = saturate(lerp(style.litDay, style.litNight, night) * building);
    // storeys gone home, storeys working late: marked in offices, a hint of it in homes
    float dark = step(storey, lerp(0.06, 0.3, style.office)), busy = step(1.0 - lerp(0.03, 0.2, style.office), storey);
    share = lerp(share, share * 0.12, dark);
    share = lerp(share, lerp(share, 0.93, night), busy);
    // the staircase burns all night
    float stairs = step(abs(room.x - floor(1.0 + 3.0 * MapHash21(seed + 9.3))), 0.1) * step(style.office, 0.5) * night;
    share = max(share, stairs * 0.95);

    lit = lerp(step(who, share), share, blur);
    float tone = MapHash21(key + 23.1);
    half3 colour = lerp(style.warm, style.cool, saturate(step(lerp(0.86, 0.35, style.office), tone) + stairs * 0.6));
    colour = lerp(colour, half3(0.42, 0.62, 1.0), step(0.965, tone) * (1.0 - style.office)); // a television
    return colour * lerp(0.45, 1.15, MapHash21(key + 57.9)) * lit;
}

// what is seen in a window, its frame included, fog not yet. t: along the wall; look: from the camera to the point
half3 WindowSeen(WindowPane w, RoomStyle style, float3 n, float3 t, float3 look, float footprint, float night)
{
    float3 ray = float3(dot(look, t), look.y, max(-dot(look, n), 0.04)); // into the wall is +z
    float edge = max(footprint, 0.01);
    float fine = RaceKeep(footprint, 0.5);                  // room for what is in it
    float blur = smoothstep(0.45, 1.3, footprint / w.bay);  // whole windows smaller than a pixel: their average
    half lit;
    half3 light = RoomLight(w.room, w.seed, style, night, blur, lit);
    half3 daylight = (SampleSH(n) * 0.5 + _MainLightColor.rgb * 0.12) * (1.0 - 0.8 * night);

    float key = MapHash21(w.room + w.seed * 2.1 + 71.0);
    half3 paint = lerp(half3(0.82, 0.78, 0.7), lerp(half3(0.62, 0.7, 0.74), half3(0.86, 0.66, 0.5), step(0.6, key)), step(0.35, key) * (1.0 - 0.7 * style.office));
    // from afar a room is one even glow, as bright as it looks near
    half3 seen = paint * 0.85;
    float glow = 1.0;
    if (fine > 0.0)
    {
        float3 box = w.box;
        float3 from = float3(clamp(w.from.x, 0.01, box.x - 0.01), clamp(w.from.y, 0.01, box.y - 0.01), 0.0);
        float3 safe = float3(abs(ray.x) < 1e-4 ? 1e-4 : ray.x, abs(ray.y) < 1e-4 ? 1e-4 : ray.y, ray.z);
        float3 reach = float3(((safe.x > 0.0 ? box.x : 0.0) - from.x) / safe.x, ((safe.y > 0.0 ? box.y : 0.0) - from.y) / safe.y, box.z / safe.z);
        float end = min(reach.x, min(reach.y, reach.z));
        float3 hit = from + safe * end;
        half3 surface = paint;
        if (end == reach.y)
        {
            // ceiling with its lamps, or the floor
            float strip = RaceBox(abs(frac(hit.z / 2.0) - 0.5), -1.0, 0.09, 0.05) * RaceBox(abs(frac(hit.x / 1.6) - 0.5), -1.0, 0.4, 0.05);
            float bulb = 1.0 - smoothstep(0.12, 0.3, length(hit.xz - box.xz * 0.5));
            surface = safe.y > 0.0 ? half3(0.9, 0.9, 0.88) + lit * 2.2 * lerp(bulb, strip, style.office)
                : lerp(half3(0.36, 0.26, 0.18), half3(0.32, 0.34, 0.38), style.office);
        }
        else if (end == reach.z)
        {
            // a door or a picture on the back wall
            float place = lerp(0.2, 0.8, MapHash21(w.room + 13.0)) * box.x;
            float door = step(abs(hit.x - place), 0.48) * step(hit.y, 2.05);
            float picture = step(abs(hit.x - frac(place + box.x * 0.5)), 0.5) * step(abs(hit.y - 1.7), 0.36);
            surface = lerp(surface, paint * 0.5, door);
            surface = lerp(surface, half3(0.25, 0.4, 0.5) + key * 0.3, picture * (1.0 - door));
        }
        else surface *= 0.8;
        // something standing halfway in: shelves, a sofa, desks
        float depth = box.z * lerp(0.35, 0.7, key);
        float3 stand = from + safe * (depth / safe.z);
        float piece = floor(stand.x / 0.85);
        float tall = lerp(0.35, lerp(2.0, 1.15, style.office), MapHash21(float2(piece, w.room.x * 3.1 + w.room.y) + w.seed));
        if (depth / safe.z < end && stand.y > 0.0 && stand.y < tall && MapHash21(float2(piece, w.room.y * 1.7 + w.room.x) + 8.0) > 0.35)
        {
            surface = lerp(half3(0.22, 0.17, 0.14), half3(0.3, 0.42, 0.48), MapHash21(float2(piece, key * 37.0)));
            hit = stand;
        }
        // lamp light falls off into the corners, daylight from the window inwards
        float lampAway = length(hit - float3(box.x * 0.5, box.y, box.z * 0.45));
        float lamp = lerp(1.25, 0.5, saturate(lampAway / (box.z * 0.75 + 0.5)));
        seen = lerp(seen, surface, fine);
        glow = lerp(glow, lamp, fine);
        daylight *= lerp(0.4, exp(-hit.z * 0.55), fine);
    }
    else daylight *= 0.4;
    half bright = lerp(0.55, style.glow, night);
    half3 interior = seen * (light * glow * bright + daylight * lerp(0.6, 1.0, fine));

    // blinds down to some height, curtains drawn aside, or shut
    float habit = MapHash21(w.id + w.seed * 1.7 + 29.0), how = MapHash21(w.id + w.seed * 0.9 + 83.0);
    if (habit < style.blinds)
    {
        float rise = (w.at.y + w.open.y) / (2.0 * w.open.y), off = abs(w.at.x) / w.open.x;
        float cloth = how < 0.45 ? step(1.0 - how * 1.5, rise) : how < 0.8 ? step(lerp(0.45, 0.8, frac(how * 13.0)), off) : 1.0;
        half3 dye = lerp(half3(0.9, 0.87, 0.8), lerp(half3(0.5, 0.58, 0.62), half3(0.78, 0.5, 0.38), step(0.5, frac(how * 37.0))), step(0.55, frac(how * 7.0)));
        float fold = how < 0.45 ? lerp(1.0, 0.82 + 0.18 * RaceStripe(w.at.y / 0.12, footprint / 0.12), RaceKeep(footprint, 0.12))
            : 0.86 + 0.14 * sin(w.at.x * 24.0) * RaceKeep(footprint, 0.26);
        half3 hung = dye * fold * (light * 0.5 * bright + SampleSH(n) * 0.42 * (1.0 - 0.6 * night) + _MainLightColor.rgb * 0.1);
        interior = lerp(interior, hung, cloth * 0.92);
    }

    // each pane hangs a hair differently, so reflections break from one to the next
    float2 tilt = (MapHash22(w.id + w.seed) - 0.5) * 0.035;
    float3 gn = normalize(n + t * tilt.x + float3(0, 1, 0) * tilt.y);
    half fresnel = style.mirror + (1.0 - style.mirror) * pow(1.0 - saturate(-dot(look, gn)), 5.0);
    float3 bounce = reflect(look, gn);
    half3 mirrored = GlossyEnvironmentReflection(bounce, 0.08, 1.0);
    mirrored = max(mirrored, unity_AmbientSky.rgb * lerp(0.35, 0.95, saturate(bounce.y * 1.5 + 0.3)));
    half sun = pow(saturate(dot(bounce, _MainLightPosition.xyz)), 700.0) * 5.0 * (1.0 - night);
    half3 glass = interior * lerp(half3(1, 1, 1), style.glass * 1.6, 0.6) * (1.0 - fresnel)
        + mirrored * fresnel * lerp(style.glass * 1.5, half3(1, 1, 1), fresnel) + sun * _MainLightColor.rgb;

    // frame and glazing bars
    float2 panes = max(1.0, round(style.panes));
    float2 share = (w.at + w.open) / (2.0 * w.open) * panes;
    float2 bar = abs(share - round(share)) * (2.0 * w.open) / panes;
    float line1 = 1.0 - smoothstep(style.frameWidth * 0.5 - edge * 0.5, style.frameWidth * 0.5 + edge * 0.5, min(bar.x, bar.y));
    half3 frame = style.frame * (SampleSH(n) + _MainLightColor.rgb * saturate(dot(n, _MainLightPosition.xyz)) * 0.45);
    return lerp(glass, frame, line1 * lerp(0.35, 1.0, RaceKeep(footprint, style.frameWidth * 2.0)));
}

#endif
