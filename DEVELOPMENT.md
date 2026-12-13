# Development timeline

[← FarmSide](README.md) · November–December 2026

FarmSide began as a shared Unity scene and grew into a three-day VR mystery. The turning point came when Kuri could respond to the same chores, doors and keys the player handled across the farm.

## November 8–9 · A shared world

The team split the project into independently editable scenes. A shared clock drove the sun, moon and stars, giving the farmhouse and fields a common time of day.

*Scene framework* `0ab690f` · *Scene layout* `d9b6578` · *Sky system* `c1ebc5d`

## November 13–20 · A working farm

The outdoor valley took shape around a maze, animated gates and a minecart. Inside the farmhouse, the team built rooms and kitchen interactions. Crop care, harvest storage and herd feeding gave the player a daily routine.

*Valley* `45b28f8` · *Kitchen* `66392c8` · *Crops* `107f869` · *Farmhouse* `878ea6b` · *Animal care* `127aab3`

## November 18–22 · Kuri learns the routine

In parallel, the team built Kuri's schedule, dialogue and first-day lessons. The second and third days introduced a shift in tone, with pursuit sequences and a separate finale scene.

*Day one* `6357dff` · *Schedule* `49dcec0` · *Day two* `f02bb85` · *Pursuit* `ccd0ad6` · *Day three* `d99967e` · *Finale* `cb8cd85`

## November 22–25 · Connecting the scenes

Outdoor farm and gate events joined indoor signals from the bed and doors. The story system began responding to those events, so a player action in one scene could advance a task or change Kuri's routine in another.

*Outdoor events* `2dd4f21` · *Indoor events* `dbd03e8` · *Story integration* `3da365e` · *Daily reset* `27e0f5b`

## November 25–December 3 · Movement and atmosphere

Kuri gained outfit changes and new poses. The team refined music transitions, facial lighting and navigation through doorways. The minecart gained a return trip, letting players go back for missed keys.

*Outfits* `9d4a990` · *Lighting and music* `96d812b` · *Navigation* `734af5a` · *Minecart* `492e1fe`

## December 7–13 · Progress and integration

The game started remembering ending progress between sessions. Restoring power became a prerequisite for taking the gate key. The team also corrected a bedtime prompt that carried into the next morning and adjusted the navigation mesh at the farmhouse entrance.

*Progress* `8bc8200` · *Gate key* `b6232ac` · *Bedtime* `580449d` · *Porch clearance* `c1aedc0` · *Integration* `655ed4d`
