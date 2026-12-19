# VFX Reconfigured 1.3.2

An addon to **Volumetric Explosion FX** (VEFX) and **Volumetric Ground FX** (VGFX) by Warnix, for Kerbal Space Program
1.12.5. VEFX draws the explosions and VGFX the engine dust and steam; this addon draws what they have no picture of, over
them, and gives one settings window for all three.

## Install

1. Install **Volumetric Explosion FX** (1.1.1 or later) and **Volumetric Ground FX** (1.1.0 or later). Both are needed.
2. Copy the `VolumetricFXReconfigured` folder into `GameData`.

Coming from VFX Reconfigured 0.x, which replaced VEFX and VGFX: replace the old `VolumetricFXReconfigured` folder with
this one, and install VEFX and VGFX again. Your old explosion and ground settings are not carried over (they were kept
in this folder); set them again in the window, where they are now saved in VEFX's and VGFX's own files.

Windows (DirectX 11). Its toolbar button opens the settings, in flight and at the Space Center.

## What it adds

**Exotic fuels** (only with the mods that add them; any part holding them), drawn over VEFX's explosion of the part:
- Antimatter (Far Future Technologies; KSP Interstellar uses the same name): the annihilation's gamma rays light a huge,
  soft-edged sphere of air in a violet-blue glow round a white-hot core, and the explosion's fire turns violet. Larger
  and fainter in thin air; only a flash in vacuum.
- Graviolium (Blueshift): an electric-blue flash, then a gravitational lens for 3 to 6 s (15 to 600 m across with the
  tank's size): the world behind bent into an Einstein ring round a small black core with a blue rim, a ring of
  stretch-and-squeeze rippling outward, and a collapse with a last blue burst.
- Lithium (Near Future Propulsion): a fountain of molten white-crimson droplets.
- Nuclear Salt Water (Far Future Technologies): blue criticality flashes.
- Fission Pulse Units (Far Future Technologies): a chain of nuclear flashes.

**Batteries**: a blue arc flash, then jets of sparks and flame vented cell after cell, hissing and crackling.

**Far Future Weaponry's weapon looks** (with BDArmory): its antimatter weapons and Mushroom Bomb get an explosion of
their own in place of VEFX's: a blinding flash and a white-hot fireball that grows, cools and rises, rolling into a
mushroom cloud (with a stem when it went off near the ground), lit by the sun; a condensation dome races out
and a ground burst throws up a ring of dust. The Mushroom Bomb's cloud has green fire pulsing in its stem and cap, and
lightning; it leaves a dark deck at the height of the weather's clouds, with thin fog on the ground beneath it, that spreads out to about 100 km and stays for three game days (saved
with the game), letting little light through and tinting what does get through green. Antimatter's fireball is clean and
white-violet, with a short violet glow of ionised air round it, and leaves a pale cloud; the Mushroom Bomb's burns
green and leaves a dark green cloud that keeps glowing. In space: a flash and a glowing shell of plasma that expands and
fades. VGFX's ground effects stay. (Switched off in the settings, VEFX's explosion is recoloured instead, as before.)

**For other mods**: an effects API (`VFXReconfigured.EffectsApi`, found by reflection): gravitational lenses, glows,
tinting spheres, glowing volumes, weapon looks and time zones. Far Future Weaponry uses it.

## Settings

One toolbar button, three tabs, for VEFX, VGFX and this addon together (each mod's settings are still saved in its own
file; a row a newer version of VEFX or VGFX no longer has is left out):
- *Performance*: VEFX's limits, rendering and draw distance; VGFX's ground effect sources, flame light and distance;
  this addon's effect count, particles, lights and distance.
- *Explosion Effects*: VEFX's general settings, fire and debris, its test explosion; this addon's exotic effects, battery
  sparks and weapon colours, and a test of each effect on its own.
- *Ground Effects*: VGFX's effects, their look, and ground marks.

VEFX's and VGFX's own toolbar buttons are hidden (Explosion Effects > Window brings them back).

## Limits

- The addon draws over VEFX's explosions and recolours them; it doesn't change how VEFX draws them. An antimatter tank's
  explosion is VEFX's usual blast of the part (with the violet glow and fire over it), not a nuclear one.
- With the weapon explosions switched off in the settings, the violet and green fire is recoloured on screen round the
  blast, so another explosion's fire right beside it is tinted too.
- With BDNukes on, BDNukes draws Far Future Weaponry's nukes in space (its plasma shell); this addon draws them in air.
- With BDNukes on, BDArmory's nukes are BDNukes' alone: VEFX's explosion of them is taken away (as is VEFX's explosion
  of a weapon another mod draws itself, EffectsApi look "none").
- Another mod's time zone (EffectsApi.TimeScale) slows only this addon's effects, not VEFX's.

## Licence

MIT. Parts of the code and shaders are adapted from Volumetric Explosion FX 1.1.1 (MIT, Warnix). See `LICENSE` and
`CREDITS.md`.
