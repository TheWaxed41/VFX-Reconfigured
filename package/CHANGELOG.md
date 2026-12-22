# Changelog

## 1.3.7
- **Fixed a stutter every 5 seconds,** worst with a big ship: the search for EVE's clouds looked through every object in
  the scene each time. It now reads EVE's own list, which takes next to no time.
- **Volumetric Explosion FX does the same search, and so stuttered too.** With EVE installed, VFX Reconfigured now holds
  it off until EVE's clouds change. Nothing of VEFX's is modified on disk, and nothing changes in how explosions look.

## 1.3.6
- **The Mushroom Bomb's cloud is no longer dimmed by the fog under the lingering cloud,** only by the lingering cloud
  itself where it lies in front. Under the deck the fog made it look too transparent.

## 1.3.5
- **Fixed:** the Mushroom Bomb's cloud was nearly invisible everywhere in 1.3.4. Seeing it through the lingering cloud
  and its fog counted the whole line of sight as if it ran under the deck: the deck's coverage was taken at the mushroom
  (always under it), not along the way. The line of sight is now stepped through, taking the deck's coverage and the
  fog's thickness at each point, so only deck and fog that really lie in front of it hide it.
- **The deck hides the mushroom less,** at half 1.3.4's strength, so its cap still shows dimly through the deck around
  it.

## 1.3.4
- **The Mushroom Bomb's own cloud lingers about a game day** (with "Mushroom Bomb's lingering cloud" on). Its fire and
  dust die down as before, then its smoke hangs on, the stem slowly thinning, and it fades over the last fifth of the day.
  It ages with game time, so it moves on through time warp, and it's saved with its lingering cloud, so it comes back
  after scene changes and reloads. Its lightning comes four times less often once its fire is out.
- **The lingering cloud:**
  - **Thicker:** from its underside (the bottom of the weather's cloud layer) up to about 8 km on Kerbin, scaled with the
    atmosphere elsewhere. The mushroom's cap stops in its middle.
  - **Varied top:** broad swells and towers, so it isn't smooth seen from afar.
  - **Wavy outline:** big lobes that grow as it spreads, with smaller ones on them, not a circle.
- **The clouds affect each other and the air:**
  - **Haze:** the lingering cloud and the mushroom cloud fade into the air's haze with distance (about e^-1 over 60 km
    of Kerbin's sea-level air, less higher up).
  - **Hidden behind the deck and fog:** the mushroom cloud is seen through the lingering cloud and the fog under it,
    where they lie in front of it, so its cap is mostly hidden inside the deck and its stem dimmed through the fog.
- **The ground dust is dark:** a dark grey-brown, where it was pale tan.

## 1.3.3
- **The Mushroom Bomb's lingering cloud:**
  - **Lower:** its underside is at the bottom of the weather's cloud layer, where 1.3.1 put its middle at the layer's
    middle. It's also thinner, at half the layer's depth (1.2–3.5 km). The cap stops at the new, lower height.
  - **Rounded edges:** its edge thins out over the last few kilometres into a rounded side, with billows bulging out
    of it. Before, the edge was a sheer wall.
  - **Starts inside the cap:** it forms there as the cap stalls, at about half the cap's size, after the rise time
    rather than one and a half times it. It thickens within 40 s.
  - **Spreads three times faster:** most of the way out in about 7 minutes, nearly all of it in about 20. Clouds
    already in a save keep their old pace.
- **The fog under it** now fills the space from the cloud's underside down to the ground, thickest at the ground and a
  haze above, and it's denser. Seen from under the cloud it's drawn in front of the cloud, so the overcast above is a
  misty grey-green rather than dark.

## 1.3.2
- **Ground fog** under the Mushroom Bomb's lingering cloud: a low, thin grey-green fog that hugs the ground and follows
  the hills. It's faint seen from above and thickens toward the horizon, about half fogged 2 km off at ground level.
  It's lit by what light gets through the cloud, so it lifts the shadowed ground rather than darkening it further.
- **Lighter under the cloud:**
  - Its shadow is a little lighter.
  - Its underside is now a dark grey, lit by light scattered through it and by the sky. It was nearly black from
    below.

## 1.3.1
- **Thunder** after the lightning. It reaches you at the speed of sound (half a minute from a flash 10 km off), quieter
  and more muffled the farther away it is, and can't be heard past 30 km. Close by it's a sharp crack and then the
  rumble; farther off, only a low rumble. It's made procedurally (three of each kind) and plays at the game's ambience
  volume.
- **The lingering cloud's shadow** is now one shadow, not two. Before, the sky-light shadow straight under the deck
  (green) and the sun's shadow (offset, nearly black) drew separately and stacked. Now it's the sun's shadow, a little
  deeper where the sky overhead is covered too. It's never black, about a third of full light, and only faintly
  green.
- **The deck itself** is lighter: a dark grey-green that's lit on top. Light scattered through it reaches its
  underside, so the underside is no longer black.
- **The Mushroom Bomb's cloud sits at the weather's height:**
  - Its cap stops rising at the weather's cloud deck, and its lingering cloud lies in that deck too.
  - That deck is the thickest of EVE's volumetric layers (Volumetric Clouds), read by reflection. Without them it's
    about 4 km up on Kerbin.
  - Its cap is rounder (less of a flattened ring, barely squashed), and its stem is thicker.
- **Antimatter is unchanged.**

## 1.3.0
- **Far Future Weaponry's Mushroom Bomb:**
  - **Its mushroom cloud** has green fire lingering in its stem and the cap's core, glowing through gaps in darker
    smoke and pulsing in waves up the stem. The fire dies down as the cloud goes. The cloud also lasts twice as long.
  - **A lingering cloud:** a thick, dark deck high in the atmosphere (where the cap stalled) spreads out from the cap
    to about 100 km over the first hour, at most a third of a small world's radius. It follows the planet's curve,
    has a frayed edge and a lumpy, sagging underside, and is lit by the sun from above and dark beneath.
  - **The deck stays for three game days** and thins out over the last one. It is saved with the game (a scenario,
    VFXR_CANOPY nodes), so it survives time warp, scene changes and reloads.
  - **Under the deck,** only a fraction of a percent of the sunlight gets through, less with the sun low, and much of
    the sky's light is blocked too. What does get through is tinted green. The Mushroom Bomb's own cloud is lit the
    same way under it.
- **Lightning in the mushroom cloud and the deck:**
  - Flashes light the cloud from inside, with two to four flickering return strokes.
  - Some strike the ground or arc across the cap as jagged, branching bolts.
  - A light follows the brightest nearby flash, and flashes light the ground under the deck.
  - In the deck, flashes come mostly within 40 km of the camera, with a few across the rest of it. There's no
    lightning above 4x time warp.
- New settings (Explosion Effects): "Mushroom Bomb's lingering cloud" and "Lightning".
- The shader bundle has a sixth shader (BlastCanopy): rebuild it.
- tools/CloudPreview: CANOPY=1 renders the deck from below, from beside it and from above.

## 1.2.3
- The antimatter and mushroom explosions follow the atmosphere they go off in. The atmosphere is read from the planet
  itself: its tropopause comes from the planet's temperature curve, and its scale height from the pressure at the burst.
  - A cloud that would climb past the tropopause stalls there. Bigger ones punch partway into the stratosphere. The cap
    then flattens and keeps spreading sideways into a wide anvil over a narrow stem. Small clouds that stay below the
    tropopause keep their usual mushroom.
  - A burst above the tropopause barely climbs and spreads out flat.
  - In thin air the cloud is thinner and more see-through.
  - The shock's condensation dome stretches upward into the thinner air, and forms only in the moister lower air.
- The shader bundle changed again: rebuild it.

## 1.2.2
- The antimatter and mushroom explosions reworked after the first test in game:
  - a mushroom cloud, not a blob: the cloud rises on a faster, game-length timeline (a 500 Mt burst is a full mushroom
    on its stem within about 30 s; small ones within 10 s), with a thicker cap and a stem that joins it;
  - much more detail: the noise comes from a tileable 3D noise volume (large lumps, billows, and fine billows eating
    into the edges), so the cloud's surface is cauliflower-like down to a few hundredths of its size;
  - a shock: a thin condensation dome races out from the fireball and fades in seconds, and a ground burst throws up a
    ring of dust that rolls out along the ground and settles;
  - a much brighter flash: the screen is washed white for a moment, with a glare round the burst that lasts a little
    longer (less of both when the burst is hidden behind terrain);
  - antimatter's cooled cloud is pale, with the violet only in the fire's glow; the Mushroom Bomb's cloud keeps glowing
    green for longer;
  - explosions up to 1000 Mt are sized properly (they were capped at 100 Mt).
- The shader bundle changed again: rebuild it.

## 1.2.1
- Fixed the shader bundle build: the new BlastCloud shader's property defaults used scientific notation, which Unity's
  shader parser rejects, so 1.2.0's bundle couldn't be built.
- The log now says why an antimatter or mushroom explosion falls back on VEFX's recoloured one.

## 1.2.0
- Far Future Weaponry's antimatter weapons and Mushroom Bomb have an explosion of their own, drawn by this addon in
  place of VEFX's recoloured one (VEFX's is taken away; VGFX's ground effects stay): a ray-marched cloud with a blinding
  flash, a white-hot fireball that grows in a fraction of a second, cools and rises as a thermal, rolling into a
  mushroom cap on a stem when it went off near the ground. Sized from the burst's energy (fireball about 61 m x kt^0.4,
  cloud top about 3 km x kt^0.25, at most 40 km), lit by the sun and the sky, drawn across both flight cameras.
  - Antimatter: a clean, almost smokeless white-violet fireball with a short violet glow of ionised air round it, then
    a pale cloud with a faint violet glow in its cap.
  - Mushroom Bomb: green fire and a dark green cloud that keeps glowing green inside.
  - In space: a flash and a glowing plasma shell that expands and fades (with BDNukes, BDNukes still draws them in space).
  - A light follows the fireball. Setting: Explosion Effects > "Own antimatter and mushroom explosions" (off: VEFX's
    explosion recoloured, as in 1.1).
- The shader bundle has a fifth shader (BlastCloud): rebuild it.

## 1.1.1
- The Mushroom Bomb's dark green smoke is now given to its own explosion (VEFX's smoke colour for that one blast),
  so other explosions nearby keep their own smoke. A nuclear cloud's smoke is still recoloured on screen (VEFX's
  nuclear look sets its own colours), and so is the fire: antimatter's violet and the mushroom's green can still
  tint other explosions' fire close by.

## 1.1.0
- VEFX's and VGFX's own toolbar buttons are hidden: all their settings are in this addon's window (setting: Explosion
  Effects > Window; switched off, they come back at the next scene).
- Antimatter's violet (and the Mushroom Bomb's green) now covers the whole explosion: the recolour follows VEFX's own
  explosion and takes its size from it (it covered only the middle; the rest stayed orange).
- With BDNukes installed and switched on, VEFX's own explosion of a BDArmory nuke is taken away (it drew a ball of
  smoke and a shockwave inside BDNukes' cloud), as VFX Reconfigured 0.16 did. Far Future Weaponry's antimatter and
  mushroom looks in air keep VEFX's blast, recoloured.
- A weapon tagged "none" by another mod (EffectsApi) gets no VEFX explosion again: that mod draws its own.

## 1.0.0
VFX Reconfigured is now an **addon** to Volumetric Explosion FX and Volumetric Ground FX by Warnix, which must be
installed. Until now it was both mods merged into one, reworked; VEFX and VGFX are now being improved upstream, and
this addon keeps only what they don't have.
- Kept: the exotic fuel effects (antimatter's glow and violet fire, Graviolium's lens, lithium's droplets, nuclear salt
  water's and pulse units' flashes), batteries' arc flash and venting sparks with their sound, Far Future Weaponry's
  antimatter and Mushroom Bomb looks, and the effects API for other mods (unchanged, version 4). They are drawn over
  VEFX's explosions.
- One settings window edits VEFX's, VGFX's and this addon's settings (each saved in its own mod's file), with test
  buttons for VEFX's explosions and for each of this addon's effects.
- Removed: its own explosion and ground effect engines (VEFX and VGFX draw those now), with the reworked explosion look
  (speed, glow time, smoke half-life, soft lighting, haze), and the compatibility with Ishiaki's Volumetric Explosions,
  Rocket Smoke and BDNukes.
- Its shaders are its own small bundle (`Assets/vfxr-windows.unity3d`).
- An antimatter tank no longer becomes a nuclear explosion (VEFX draws its usual blast); the Mushroom Bomb no longer
  leaves a green fire at ground zero.

## 0.16.0
- With BDNukes installed and switched on, BD Armory's nukes are left to it (its own cloud), except a weapon another
  mod tagged with a look (EffectsApi.SetPartLook; Far Future Weaponry tags its antimatter and mushroom looks "none" in
  space, where BDNukes draws them too). Compat.BDNukes reads its NukeSettings.Current.enabled.

## 0.15.1
- Glowing volumes are no longer cut off dead where they meet the ground, the sea or a craft: past a surface their
  light dies away over a short distance, so a beam of light sinks into the water instead of ending in a flat edge.
- Needs the shader bundle rebuilt.

## 0.15.0
- For other mods: **glowing volumes** (EffectsApi version 4, `GlowVolume`). A soft-edged glowing capsule or sphere,
  drawn in 3D: its light is added along every view ray through it, so it looks the same from every side, things in
  front of it hide it, and things inside it are lit up within it. Far Future Weaponry's Stone Burner uses it for its
  blast and its column of light.
- Needs the new shader bundle: with an older one, nothing changes (Far Future Weaponry draws its own flat effect).

## 0.14.0
- **Softer, more natural lighting of fireballs and smoke**, after Ishiaki's Volumetric Explosions (CC BY 4.0):
  - Smoke shows the square root of the light on it: shadows are lifted (deep, never black), sunlit tops don't burn out,
    and billows read as soft grey relief. At night a smoke cloud still shows by what little light there is.
  - Less light reaches the clefts between billows, and the open sky lights a cloud's top more than its underside.
  - The fire lights the smoke wrapping it orange by day too, further into the cloud; hot soot glows; the fire shows
    through the smoke rolling over it a little more.
  - Thin dark smoke is a paler grey haze instead of a black fringe.
  - The hottest fire goes over to pale yellow-white, as a camera sees it, and a fireball keeps a soft glow round it by day.
  - Nuclear clouds keep their shape and get the same soft light and shade, plus a dark crust over the fireball while
    its gas still glows (the fire showing through its gaps), and a white-hot fireball that goes over to white.
  - New slider: Explosion Effects > Fire & smoke > *Soft lighting* (0 to 100%, default 100%; 0 is the lighting of 0.13).
- Needs the new shader bundle: with an older one, explosions look as in 0.13.

## 0.13.0
- Alongside Volumetric Explosions, antimatter's fire is **violet** again, as VFX Reconfigured drew it: a blast from
  antimatter tanks, and Far Future Weaponry's antimatter weapons. Volumetric Explosions still draws the blast; VFX
  Reconfigured recolours the fire seen in it (warm, bright colours take the new hue at the same brightness), within a
  region that follows the blast and, for a nuclear one, its rising cloud.
- Far Future Weaponry's **Mushroom Bomb** (the "mushroom" look) has green fire and dark green smoke over Volumetric
  Explosions' or BD Armory's blast, and a burst near the ground leaves a green fire burning at ground zero for 40 s
  (drawn by Volumetric Explosions as something burning, in its engines' green).
- The recolour needs the new shader bundle: with an older one, the colours are left as they are (and the log says so).
- Not possible yet: slowing Volumetric Explosions' explosions inside Far Future Weaponry's tachyon field, and colouring
  its blasts from the start. It offers no way to ask for either.

## 0.12.0
- Works with Ishiaki's **Volumetric Explosions** (and **Rocket Smoke**) instead of warning against it. With Volumetric
  Explosions installed and switched on, it draws every explosion, BD Armory's too as its own settings say, and VFX
  Reconfigured draws no explosion, wreckage, ground fire, fire trail or building collapse of its own, and hides none of
  the game's or BD Armory's (they are that mod's then). It still draws what that mod has no picture of, with nothing
  else under it: Graviolium's blue flash and gravitational lens; antimatter's ionised-air glow; a battery's arc flashes
  and venting jets of sparks; lithium's molten droplets and glare; salt water's criticality flashes; pulse units' chain
  of flashes; their spark sound; and Far Future Weaponry's antimatter glow on its weapons' blasts.
- With Volumetric Explosions, a part's blast is drawn by it from what the part held. A new config
  (`Configs/VolumetricExplosions.cfg`) tells it what the exotic resources burn as: antimatter as hydrogen (a clean,
  nearly smokeless flame) sized to the yield VFX Reconfigured draws, lithium as burning metal (white flash, pale smoke),
  nuclear salt water as a steam explosion. Batteries are its own already (a blue-white flash by their charge).
- A full antimatter tank (1 kt and up as drawn) and a magazine of fission pulse units are handed to Volumetric
  Explosions' nuclear explosion (flash, fireball, mushroom cloud, dust, shock front), which its resource list alone
  would cap at a 45 m fireball. Several tanks of one craft going up together make one.
- With Rocket Smoke running too, the ground effects leave launch pads to it (its trench clouds and the deluge's steam);
  engine dust everywhere else, water spray and vacuum ejecta stay.
- The explosion settings say when Volumetric Explosions is drawing the explosions.
- Needs BDArmory Lite 2.4.1 or later alongside Volumetric Explosions: an older one hid BD Armory's explosions for VFX
  Reconfigured even where Volumetric Explosions left them to BD Armory.

## 0.11.5
- Clouds behind an explosion no longer show through it. 0.11.4 took the cloud on a ray as spread evenly from where
  the ray enters the cloud layers' altitudes; a mushroom cap in clear air at those heights, with scattered clouds far
  behind it, was taken as partly inside cloud, its opacity was cut and the clouds behind showed through. That spread is
  now used only with the camera inside a cloud layer; otherwise the cloud is where EVE's distance puts it (as in 0.11.3).
- Shaders changed (CloudHide.cginc): rebuild with Unity (`tools/make.py`).

## 0.11.4
- With the camera inside a cloud layer, the part of an explosion within the layer is hidden by the cloud between it and
  the eye, as much as that cloud lets through. It showed as if in clear air: the cloud on that ray is, on the whole,
  further away than the explosion. The cloud is now taken to begin where the ray enters a cloud deck (at the eye inside
  one), from the layers' heights, with EVE's distance saying how far it reaches. Ground-level fog and rain do not count
  as a deck, so an explosion in front of the clouds still shows fully.
- Kerbin no longer glows all over when zoomed far out after an explosion. The explosion's light (and the engine
  plumes' ground light) also lit the small model of the planet drawn from far away; they now light only the real
  surface.
- Shaders changed (CloudHide.cginc): rebuild with Unity (`tools/make.py`).

## 0.11.3
- Thin clouds no longer hide an explosion behind them completely: how much shows depends on how much light the cloud lets
  through, as EVE does it. EVE blends its clouds in Scatterer's untonemapped light; the explosion was dimmed on the
  screen's tonemapped colour instead, so a cloud letting a tenth of the light through turned a white-hot fireball nearly
  black. It is now dimmed in the same light (Scatterer's tonemapper undone, then applied again): a bright fireball glows
  through a thin cloud, a thick deck still hides it. The same goes for the glare, the glow of lit air, the antimatter
  glow and the core glare.
- Shaders changed (CloudHide.cginc, so Composite, NukeGlare, ExoticGlow, HeroFlare): rebuild with Unity (`tools/make.py`).

## 0.11.2
- Explosions in front of EVE's volumetric clouds show in full again. 0.11.1 took the whole height of the cloud layers
  (ground haze up to the top of the deck) for evenly spread cloud, so an explosion in front of a dense deck was dimmed
  almost as if behind it. The explosion is now compared with EVE's own distance to the clouds on each pixel: nearer, it
  shows fully; beyond, the clouds hide it. (Without that distance, from other EVE builds, the layers are still used.)
- No more glowing outline round an explosion hidden behind clouds. The nuclear glare and the glow of lit air round it,
  the antimatter glow and a fireball's core glare are drawn separately and were never hidden by the clouds; they are
  now. The faint edge of the cloud also takes its depth from further around, or from the explosion itself.
- The spark hiss of a venting battery or burning lithium stops while the explosion is frozen (photo mode, time zones).
- Ground effect settings are no longer written to disk at every step of a slider drag: they apply at once and are saved
  when the mouse is let go, or with the settings window's own delayed save.
- Shaders changed (Composite, NukeGlare, ExoticGlow, HeroFlare; new include CloudHide.cginc): rebuild with Unity
  (`tools/make.py`).

## 0.11.1
- Explosions behind EVE's volumetric clouds are hidden by them again. EVE (the raymarched clouds preview) lays its clouds
  over the scene at the start of the transparent pass, long before the moment 0.3.x looked for them, so large explosions
  were always drawn over the clouds. The explosion is now dimmed by EVE's own cloud image (how much light gets through
  the clouds on each pixel), by the share of that cloud lying in front of it: wholly behind a deck it disappears, inside
  one it fades with depth, below or in front of the clouds it shows in full. Ground-level fog and rain layers count too.
  No more full-screen copy of the image for this.
- With Scatterer: the front of a fireball no longer keeps Scatterer's sky and EVE's clouds from being drawn behind it
  (its soft edge showed the dark scene behind them). The front now goes into the depth buffer after them.
- Fixes from a code review:
  - Time zones from other mods (EffectsApi.TimeScale: Far Future Weaponry's tachyon field) now work. A zone set in
    LateUpdate was always one frame old when read, and was ignored.
  - Flames on burning wreckage stop with the rest in photo mode's freeze and in time zones.
  - Rebuilding the effects (changing a setting such as the number of explosions) no longer leaks the slots' meshes.
- Shaders changed (Composite; new FrontDepth replaces CloudProbe): rebuild with Unity (`tools/make.py`).

## 0.11.0
- A "debris" weapon look for other mods (EffectsApi.SetPartLook; Far Future Weaponry's Tachyon Gun): a part
  destroyed while tagged breaks apart, drawn as its wreckage only, with no fireball, fire or smoke trail. A warhead or an
  exotic fuel inside still goes off.

## 0.10.1
- Time zones (EffectsApi.TimeScale) now stop fire and smoke too:
  - The fire volumes and flame sheets flickered on the global shader clock. They now run on their own explosion's
    clock (`_FxLag`, the time it has missed). That also makes photo mode freeze them.
  - Flying wreckage, its fires and smoke trails slow and stop inside a zone.
- Shaders changed (FireVolume, Flame): rebuild with Unity.

## 0.10.0
- EffectsApi 3 (for Far Future Weaponry's tachyon field):
  - `TintSphere`: a sphere that tints everything inside it, with a crisp rim and a faint lattice on its surface,
    visible from inside and out. New shader, `TintSphere.shader`.
  - `TimeScale`: explosions inside a zone slow down or stop (their volumes and particles), until it lets them go.
- Gravitational lens (Graviolium tanks, and other mods' lenses): seen from close by, a lens no longer jumps to about
  twice its size when its ripple ring ends. It shrank to fit the ring's quad; it now shrinks by its own reach.
- Shaders changed: rebuild with Unity.

## 0.9.0
- EffectsApi 2 (for Far Future Weaponry): `LensCore`, a lens with a black core of any size (none at all: bent space
  without a black hole), and `SetLookAt`, a look for explosions near a point for a few seconds.
- The "antimatter" weapon look: a pink flash and a cloud at under half the opacity. Antimatter tanks are unchanged.
- Fixes for weapon looks: a "none" bomb broken unarmed shows its ordinary wreckage (it showed nothing), and a tagged
  bomb still on its plane no longer hides explosions near it.

## 0.8.0
- Effects for other mods (Far Future Weaponry): a public `VFXReconfigured.EffectsApi` with a gravitational lens and a
  glow (drawn over everything, like the Graviolium lens and exotic flashes) and weapon looks. A weapon part can be tagged
  "antimatter" (the antimatter blast at its own yield), "mushroom" (green flames, dark green smoke) or "none" (no explosion
  or wreckage drawn: the other mod draws its own effect).
- Green flames in the explosion and nuclear shaders, for the mushroom look (shaders changed: rebuild with Unity).

## 0.7.0
- New settings window: one plain look (the BDArmory Lite style) and three tabs instead of eight pages.
  - Performance: limits, rendering (volumetric explosions, resolution, detail, distortion, lighting, engine flame light,
    adaptive, video memory saver) and draw distances.
  - Explosion Effects: General, Fire & smoke, Debris & impacts, Nuclear.
  - Ground Effects: Effects, Look, Ground marks. Shows four ground effect switches (dust, launch pad steam, water
    spray, vacuum ejecta), the engine flame light and the number of ground effect sources, which were config-file only.
  - Shorter labels and hints; rows that depend on another switch are greyed out while it's off.
  - Removed: the five other window themes, layouts, opacity and size; Quality and Quick setup presets; the Intensity
    slider; the Compatibility page; the look editor (and its "compare with 1.0"). Values already saved are kept (the
    look editor's comparison is always off).
  - Defaults now also resets the ground effects.

## 0.6.0
- Spark sound: a hiss with crackling pops while battery or lithium sparks fly, and a pop as each battery jet bursts out
  (3D, at the ship volume, silent while paused). Generated by the mod: no sound files.
- Spark jets about ten times bigger in reach: battery sparks shoot up and out at 70-130 m/s (lithium droplets
  30-70 m/s), reaching 100 m and more, wider (20-45 cm) and much denser (500-1,500 a second), gone within 1-3 s; the
  battery's jet flames are bigger too.
- Fix: a battery's blue arc flash never showed (the explosion's volume was drawn over it). It, and the other short
  flashes (antimatter, Graviolium, nuclear salt water, pulse units), are now drawn over everything, with a crackling
  blue flash and blue light for about a second and a half.

## 0.5.1
- Spark jets you can actually see: battery and lithium sparks were 3-7 cm dots with ~20 cm streaks (a pixel at most from
  a normal camera distance) and shared the 256-particle ember pool. They now have their own system (up to 1,500), are
  drawn as long motion-blurred streaks that stay visible from afar, white-hot cooling to orange-red, falling and
  bouncing off the ground, and come much denser (a battery jet: 150-600 sparks a second at 14-30 m/s, with flame along
  the jet).
- A battery or an exotic fuel tank keeps its own effect: next to an exploding tank it was merged into that fireball,
  and its sparks (or glow, or lens) never appeared.

## 0.5.0
- More exotic fuel explosions (Explosion look > Exotic fuel explosions), for any part holding them:
  - Lithium (Near Future Propulsion): a white-crimson metal fire. A white flash, then a flickering glare that lights the
    land pink-white, a fountain of molten droplets, crimson-tinted flames, dense white smoke, and a fire left burning
    where it lands. 6 to 30 s by the mass of lithium.
  - Nuclear Salt Water (Far Future Technologies): the solution pools into a critical mass. Blue criticality flashes
    (a fraction of a second, repeating twice more, weaker, as the boiling solution falls back together), a steam
    explosion with a pale fireball, and a white steam cloud with a faint grey haze.
  - Fission Pulse Units (Far Future Technologies): a chain detonation. 3 to 7 units (1 kt each; 3 for FFT's smallest
    magazine) go off one after another a fraction of a second apart, each a blinding flash, around a dusty grey-brown
    mushroom of their combined yield.
- Batteries vent like real cells in thermal runaway: after the arc flash, jets of sparks and flame burst out one after
  another (1 to 4 jets, 1 to 7 s by charge), each with a pop, under grey-white smoke.

## 0.4.1
- Fix: a large black square at an antimatter blast and at the start and end of a Graviolium lens. The glow's soft
  edge overflowed against the sky (its depth is the far plane) and drew NaN, as black, over the glow's whole quad.
- Antimatter's fireball and cloud glow violet-blue round a white-hot core instead of a nuclear fireball's red-orange.

## 0.4.0
- Exotic fuel explosions (setting: Explosion look > Exotic fuel explosions), for any part holding the fuel; nothing
  changes without the mods that add it.
  - Antimatter (Far Future Technologies): drawn at a tenth of FFT's 36 GJ per unit (its tanks: about 10 kt to 260 kt;
    small amounts a bomb-sized blast). A violet-blue glow of ionised air several fireballs wide (wider and fainter in
    thin air, only a flash in vacuum) round a white-hot core that glows half as long as a nuclear one, lighting the land
    violet-white; a clean, pale lavender-to-white cloud with no soil drawn up.
  - Graviolium (Blueshift): an electric-blue flash and light, then a gravitational lens (15 m to 600 m with the amount,
    3 to 6 s): Einstein ring and arcs, a black core with a blue rim, a gravitational-wave ring rippling outward, then a
    collapse with a second ring and a last blue burst. The lens bends everything behind it, clouds and explosions too.
  - Visual only: no damage is added.

## 0.3.3
- Explosions inside a cloud layer are now hidden by it in part, by how deep in the layer they are: seen from above, a
  nuclear stem standing in the cloud deck disappears into it while the cap above shows. Before, only an explosion
  wholly below (or above) the whole layer was hidden, and EVE's Kerbin layers merge into one band from 1.75 to 11.5 km,
  so nothing in that band was ever hidden. Needs the shader bundle rebuilt (tools/make.py does it).

## 0.3.2
- Cloud diagnostics: KSP.log now says whether EVE's cloud layers were found (and why not), every layer's altitudes,
  the cloud materials' render queues, and when the video memory saver turns off hiding explosions behind clouds.

## 0.3.1
- Atmospheric haze varies with height: a cloud reaching into thin air is hazed less at its top than at its base.

## 0.3.0
- Atmospheric haze: distant explosions, nuclear clouds, splashes and engine ground clouds are veiled in the sky's colour
  by the air between them and the camera, like the land around them (they stayed crisp and saturated). Original model:
  the air's real density along the view, blue-shifted with distance, warmer at dusk, dark at night; follows Scatterer's
  strength for the planet when installed. Setting: Explosion look > Atmospheric haze.

## 0.2.0
- New default window theme, Simple: the BDArmory Lite look (near-black, grey, white, orange).
- Explosion brightness setting (default 1.4): a brighter, whiter-hot flash (1.0: the original, dimmer and redder).
- The glow lasts by explosion size: small blasts flash briefly, big ones glow up to three times the setting; nuclear
  fireballs by yield (the setting is a 20 kt bomb's; a megaton glows about a minute).
- Smoke shadows are no longer drawn on things near the camera (they painted dark, smoky patches on your own craft
  when flying low past explosions), and can be turned off (Explosion look > Smoke shadows).

## 0.1.0
First version: Volumetric Explosion FX 1.1.1 and Volumetric Ground FX 1.1.0 in one mod, with reworked explosion timing
and look, part-dependent explosions, BDArmory arming awareness, nuclear air bursts, launch-pad-only plumes and fainter
jet dust, and one settings window. See README.md.
