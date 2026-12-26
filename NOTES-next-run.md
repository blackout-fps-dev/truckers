# Truckers — notes carried between builds

## What build 1 is

A working Android build of a Truckers of Europe 3 style driving game: one Scania R440
tractor (K1) with a container trailer (T1), a desert road, a chase camera and a cab
camera, a live instrument cluster, recorded engine/wind/tyre sound, and a manual or
automatic gearbox.

The project lives in this repository. The build line lives in the public
`blackout-fps-dev/nightfall-ci` repository on branch `truckers` (workflow
`truckers.yml`), and the device run lives on branch `truckers-emu`
(workflow `truckers-emulator.yml`). Pushing to `ci-trigger.txt` on `truckers` or
`emu-trigger.txt` on `truckers-emu` starts a run.

## Things that cost builds, so they are written down

- **K1 arrives upright.** It needs no rotation. A four-quarter-turn search that scored
  "glass above the tyres" picked a 180 roll and laid the truck on its roof, because the
  material named `HL_Glass` is the **headlight** glass, not the windscreen (upright it
  sits at y = 0.81 m), and the group taken for the tyres is the front bumper. Judge
  orientation from pictures (`pose-0..3.png` are rendered for exactly this), not from
  material names.
- **The cockpit eye** is placed from the driver seat's bounds and the front glass's
  z, not from typed model coordinates: eye = (seat.x, seatTop + 0.06, glass.z - 0.80).
- **The cluster** must be an overlay canvas, because a camera-plane canvas is occluded by
  the dashboard. Overlay canvases do not render into a RenderTexture, so the stills pass
  switches it to a camera canvas at 0.3 m for the picture only.
- **The dunes** are hard-clamped so their near edge can never come inside 60 m of the
  centre line, and there is a 2 m gravel shoulder each side of the carriageway.
- **The trailer** model is narrow for its length; it is scaled to 7.2 m long and widened
  to 2.44 m, which puts the container at real proportions. Its own wheels are hidden
  (three duplicate copies each) and replaced with cylinders plus a rim and an axle bar.
- **Wheel colliders never made contact on the device.** The road has a collider (a
  startup raycast hits `Road` at y = 0.02) and gravity is on, yet the whole rig fell from
  the first frame. Build 1 therefore drives on box colliders with an arcade drive.
  Next attempt: place each wheel collider from the **visual wheel mesh's world bounds**
  (centre and radius off the renderer), and confirm the radius is the tyre's, not the
  hub's. Also keep `Time.maximumDeltaTime` at 0.1: at 0.4 fps an uncapped frame hands the
  solver a 2.5 s step and no collider survives it.
- **The emulator is a software renderer.** Its frame rate is a sanity number, not a phone
  number. The app logs a real 5 s average as `TRUCKERS: fps`, and the startup log carries
  the triangle count, the ground raycast, and the truck and trailer heights.

## Next pass, in the order it matters

1. Bring the cab up to "exactly real": sink the cluster into the dash face, add a gear
   lever, pedals and a working interior mirror, and give the dash a real material.
2. Wheel colliders from the visual wheel bounds, so suspension and steering feel come
   back and the arcade drive can go.
3. Sky and haze: the horizon still reads as a band rather than distance.
4. Traffic, a destination, and a reason to drive.

## build 26: drive the velocity, not the force, and log the pedals

The truckers-24 device run showed speed 0.0 km/h for 150 s with the engine on, gear 1
and 550 rpm at idle. Two things had to be separated: whether the touch reaches the
physics at all, and whether the physics can move the body.

The arcade body is a box sliding on the road physics material. Static friction there is
mu * g = 0.21 * 9.81 = about 2.0 m/s2, which is more than the honest 1.15 m/s2 drive, so
AddForce could never move it no matter what the throttle did. The drive now integrates
the velocity directly at the same 1.15 m/s2, so the acceleration stays honest and the
road friction still does its job on grip and cornering. Brakes and the handbrake now do
nothing at rest, so a stopped truck cannot be pushed backwards by its own brakes.

TruckStats now logs throttle, brake, handbrake, gear, engine and rpm, and writes a line
every half second while a pedal is down, so a four second press shows up in the log.

## the floating cluster: it is a screen overlay, not a thing in the cab

TruckGauges builds a Canvas in RenderMode.ScreenSpaceOverlay and draws the cluster panel
on it at localScale 0.72. An overlay canvas is composited over the finished frame, so no
amount of moving it in the scene will make it sit in the dash, and the wheel rim can never
occlude it. That is why it reads as a flat black rectangle floating above the steering
wheel.

To fix it properly the cluster has to become geometry in the cab: switch that canvas to
RenderMode.WorldSpace, parent it under the cab at the binnacle position, scale it in metres
rather than screen fractions, and let the depth test put the wheel rim in front of it where
the rim really is. The HUD (speed, gear, fps, buttons) stays an overlay; only the cluster
moves into the world.

Order the parent set: movement first, then the cluster, then the horizon, then the cab
lighting. Do not touch cosmetics until the truck drives.

## how to build the binnacle, concretely

In TruckGauges.Build(): drop the CanvasScaler, set canvas.renderMode = WorldSpace, give the
canvas RectTransform a sizeDelta of 512x262 and a localScale of about 0.0008, which makes
the cluster roughly 0.41 m by 0.21 m, the size of a real Scania cluster. Parent it under the
cab (not the camera) and place it just proud of the dash face, below the wheel centre, so it
sits between the dash surface and the rim instead of behind the dash. A world-space canvas
depth-tests, so the rim will occlude it where the rim really is, and the cluster will not
overlap it from the driver's eye.

The old code moved to Overlay because a plane canvas disappeared behind the dashboard. That
is a placement problem, not a reason to leave the world: the panel has to be in front of the
dash face, not inside it.

Then give it a binnacle so it reads as recessed rather than pasted on: a dark bezel frame
around the panel and a hood over the top, both as small boxes in the cab, in the same dark
plastic material as the dash. Keep the HUD an overlay.

## why it never moved: a floating tractor welded to a buried trailer

From the truckers-29 build log: the truck's box colliders bottom out at y 0.050 while the road
surface is y 0.020, so the tractor hangs 3 cm in the air touching nothing. The trailer's box
collider is centred at y 0.60 with height 1.20 on a root at y 0, so its bottom is y 0.000,
which is 2 cm inside the road. A ConfigurableJoint locks xMotion, yMotion and zMotion between
them, so the two are one rigid body: the trailer's penetration contact holds the pair up and
the joint cancels any velocity put on the tractor alone. That is the whole "never falls, never
moves, throttle ignored" story, with no kinematic flag involved.

Fixed by placing the truck root at the road's own y, offsetting the trailer box by the same
amount, and driving both bodies together.

Lesson for the wheel-collider pass: a collider that is not exactly on the surface will either
float or bury, and a joint between the two makes one bad number hide the other.

## the sledge: why an honest drive could not move an honest truck

Build 28 put both bodies exactly on the road (truck y 0.02, trailer y 0.00) and the drive
still read vel 0.00,0.00,0.00 at thr 1.00. The contact was eating the motion, and the
arithmetic says why: a box collider is a sledge, so its resistance is mu * m * g =
0.21 * 12,500 * 9.81 = 25.8 kN, while the honest drive is about 7 kN for the pair. A velocity
injected per step is about 144 kg m/s and the contact can absorb about 515 kg m/s per step.

Real tyres roll. Rolling resistance is 0.01 to 0.02 of the load, not a fifth of it. The truck
and trailer boxes now carry a "TruckRolling" physics material at 0.02 with Minimum combine,
the road keeps 0.35, and braking, drag and cornering grip stay in code. Never raise the drive
rate to beat friction: fix the resistance model instead. That is the parent's standing rule.

## build 30: the cluster becomes cab geometry, and the engine revs off road speed

TruckGauges now builds a WorldSpace canvas scaled to 0.41 m by 0.21 m and places it at the
binnacle: 0.78 m in front of the driver's eye and 0.21 m below it, facing the driver. The
wheel rim is opaque geometry in front of it, so the rim occludes it where the rim really is.
If the panel comes out hidden inside the dash, move it forward, not back to an overlay.

TruckVehicle now takes wheel rpm from road speed when there are no wheel colliders, so the
engine revs through its range instead of sitting at 798 rpm and half torque.

## build 49: the markings were behind the faces, and the sky gets a horizon

Two things came out of build 48's still.

The cluster was two black dials because of a **layer order bug**, not a colour one: the face
disc sat at z = +0.001 (toward the driver) while the ticks sat at z = 0 and the needles at
z = -0.002, so the disc covered its own markings. Every layer now has its own offset toward
the driver: panel 0, face 0.002, ticks 0.004, needle pivot 0.006. The faces also went back to
a real cluster's scheme — near-black bezel and faces, white ticks, amber and red needles.
The needles were also sweeping the mirrored arc (`rotation = +a` while a quad rotated by `+a`
points at `(-sin a, cos a)`), so they pointed away from their ticks; the angle is now `-a`
running from the left of the dial to the right.

The horizon was a hard line because the ground is fogged and the **skybox is never fogged**,
so the haze (tan) and the sky (pale yellow) could never meet. `SkyDome.cs` builds a gradient
dome whose colour at the horizon is the fog colour itself, drawn in the Background queue with
no depth write so it can never occlude the ground. Fog density went from 0.00095 to 0.0024,
which puts the ground at 91% haze by 600 m: the road dissolves instead of converging to a
point. `Assets/Truckers/Resources/SkyGradient.shader` is the dome's shader and the material
asset is created beside it, so both ship in the build.

## build 50: the dome was losing to the skybox pass

Build 49's dome built, had a material, had a mesh, and drew nothing: the stills sky was pixel
for pixel the same as build 48's. A mesh in the Background queue loses to the camera's own
skybox pass, which draws over it. The dome is now in queue Geometry-10 (after the skybox,
before every opaque object) with no depth write, and both cameras clear to a solid colour
equal to the fog colour instead of the skybox, so there is nothing left to draw over it. If
the dome ever fails again the sky falls back to that flat haze rather than to a hard line.

The fog also measured weaker than expected in the still: the ground at the horizon was only
about 60% of the haze colour at 0.0024, so it is 0.0030 now. The stills log prints the dome's
renderer state (`TRUCKERS: dome check visible ... verts ... shader ... queue ...`) on every
render, so a silent dome can be diagnosed from the log next time instead of from a guess.

The cluster reads now: white ticks and coloured needles in the wheel opening. The needles are
parked at the left of the dial in Build() because a still never runs Update, so the still
shows what a parked truck shows.

## the cluster has to look like a cluster (user's verdict on build 49's still)

The user looked at the picture and said it is still wrong: a black rectangle with hard edges
sitting **on** the dash rather than in it, dials with no numbers, no bezel and no glass face.
His four requirements, in his order: the plate takes the shape of the opening and sits inside
the dash; a bezel round the dials; numbers on the dials; a light glass face that reflects.

What changed for build 51:

- **Shape.** The plate is a superellipse (rounded rectangle), not a rect, and it sits inside a
  larger near-black recess plate 12 mm further back, which gives the shadow gap that reads as
  sunk. Both have a side wall, so the shell has visible thickness.
- **Housing.** A flared band runs from the binnacle's edge outward and 45 mm forward, so the
  flat edge of the panel is hidden behind its own hood and the cluster is framed by the dash
  rather than pasted onto it.
- **Numbers.** The dial faces are printed textures now (Assets/Truckers/Textures/dial-*.png,
  drawn by a PIL script): 0-120 km/h in 20s with 10 km/h ticks, and 0-24 x100 r/min in 4s
  with a red band from 19. The tick quads and the flat black faces are gone.
- **Bezel.** A metal ring round each dial, proud of the face.
- **Glass.** A quad with a soft diagonal reflection streak, Unlit/Transparent, 12 mm in front.

Cost: the cluster is about 1,340 triangles and about 12 draw calls, up from 232 and 5.

The dial textures are imported uncompressed with mipmaps, because a compressed 1024 dial turns
the numerals to mush at the size this is actually seen.

## build 52: the printed face was mirrored, the scale ran backwards, and the glass was a veil

Build 51 put numbers on the dials and a bezel round them, and three things were wrong:

- **Mirrored.** The cluster faces the driver, so its local +X points to the driver's *left*:
  a texture mapped with `u = 0.5 + x` appears mirror-imaged, and every numeral read backwards.
  The dial uv is `u = 0.5 - x` now. (Working it through: local (x,y) shows on screen at (-x,y)
  and samples the texture at dx = -x, so the driver sees the printed face exactly as drawn.)
- **The scale ran backwards.** `a = 135 - 270*v/vmax` puts zero at the lower right and full
  scale at the lower left. A gauge reads zero at the lower left and sweeps clockwise, so it is
  `a = -135 + 270*v/vmax` now, and the needles follow: `rotation = Lerp(-135, 135, t)`, not the
  negative of it, and the parked pose is -135.
- **The glass was a grey veil.** A full-face quad at 0.20 alpha with a hard rectangular edge
  made the cluster look like a grey box and hid the dials. It is a rounded plate the shape of
  the binnacle now, with a soft glow at the top and one narrow streak, peaking at 0.10 alpha.

Judge a printed dial by reading it in the still: numerals upright, zero at the lower left. A
symmetric tick pattern will happily look correct while the numbers are upside down.

## build 53: rounder, lower, thinner needles, and a glass that is a streak not a fog

Build 52 read correctly (numbers upright, zero at the lower left, red band at the top end) but
still looked like a boxed-in panel. A superellipse with exponent 3.6 is a rounded rectangle;
2.4 is a binnacle. Width 0.345, height 0.20, dropped to 0.21 below the eye and pushed back to
0.565 m, so its top edge sits under the dash's brow instead of above it. Needles thinned from
0.075 to 0.055 of the dial radius. Bezel brighter. The glass lost its broad glow (which read as
fog across the top half) and kept one narrow angled streak plus a 0.02 tint. Speedo moved to
the driver's left and the tacho to the right, which is where the real cab has them: the
cluster's local +X is the driver's left, so the speedo is the +X dial.

## build 54: separate the faces from the bezel, soften the streak, lift it a little

Build 53 read well but the dial faces were the same value as the panel (10,11,12 against 0.035),
so the two dials merged into one dark blob instead of reading as two instruments in a housing.
The faces are 21,22,26 now. The glass streak had a hard edge where it stopped; it is a smooth
quadratic falloff at 0.105 peak plus a 0.018 tint. Dropped back to 0.196 below the eye so the
dials clear the wheel's hub, dials at 0.385 of the height and 0.225 of the width apart so both
fit inside the rim opening, bezel ring wider and brighter.

## build 55: the glass is a reflection line, not a band

A broad bright band across the top of the binnacle reads as a smudge on the glass however soft
its falloff is. Build 55 leaves a 0.014 tint and one thin specular line at 0.115 peak, angled
across the upper left, which is what a single reflection actually looks like. The housing is
0.085 rather than 0.055, so its edge reads as a hood rather than a black outline.

## build 56: the cab lamp casts shadows, and the binnacle has a backlight

The flat point fill light made the interior one even grey: nothing was darker than anything
else, so the dash had no overhang and the binnacle looked stuck on a wall. There is a spot lamp
in the roof now, pointing down and forward, with soft shadows, so the dash's own brow throws a
shadow into the recess under it. A faint warm point light sits 44 cm in front of the eye on the
binnacle, so the dash around the cluster picks up a little of its glow. Ambient drops from 1.05
to 0.92 so the shadow is visible at all.

## build 57: the controls are glass buttons, and the dev readouts are gone

The user looked at the device screenshot and the first thing he named was the on-screen buttons:
grey empty squares with English letters. What he asked for, and what this does:

- Round glass buttons on a generated sprite (`Assets/Truckers/Textures/ui-circle.png`, a white
  disc with a brighter rim and a soft edge, tinted per button), not rectangles. Pressed state
  brightens.
- Truck-game layout: steering at the bottom left as two round buttons, GAS (green, largest) and
  BRAKE (red) at the bottom right with the handbrake above the brake, the gear badge at the
  bottom centre, ENGINE and CAM at the top right.
- `MANUAL`, `G+`, `G-` are gone. They were development tools. The gear readout shows D, N, R or
  OFF and the box shifts for the player, because with those buttons gone there is nothing to
  shift with until the in-cab lever exists.
- The frame counter and the `CAMERA: CAB` text are gone from the screen entirely. The app still
  logs fps to logcat, so the number is still available to whoever needs it.

The HUD is a ScreenSpaceOverlay canvas, which never renders into a RenderTexture, so no editor
still shows it. The UI can only be judged from a device screenshot.

## build 58: the buttons came out white, so the colour is in the sprite now

Build 57's layout was right and every button rendered white: `TouchButton.Awake` set
`image.color = normalColor` with the old default (white 0.28) before the HUD could assign its
own colour, and the Button controls never showed their tint either. Rather than fight the tint
path, the disc colours are baked into their own sprites now (`ui-glass.png` dark, `ui-gas.png`
green, `ui-brake.png` red), the Images are explicitly white, and a press also scales the button
to 0.94 so the feedback does not depend on the shader at all.
