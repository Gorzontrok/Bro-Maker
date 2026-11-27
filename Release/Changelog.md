## v2.7.0 (unreleased)
- Add utilities for reducing boilerplate code across custom bros.
- Fix bug with logging on Linux
- Fixed frozen custom bros never thawing.
- Fixed custom bros not spawning, unlocking or displaying correctly.
- Fixed custom bros dying in IronBro keeping their flex power and not restarting levels the way vanilla bros do.
- Fixed switching to a custom bro or playing its unlock cutscene while paused breaking the level.
- Fixed bros given the ShotgunFlame projectile firing plain bullets.
- Fixed one broken bro stopping the other bros from loading.
- Added an Issues panel and in-game notifications for mod errors and warnings.
- A misspelled key in a bro's JSON now shows as a warning.
- Added custom backgrounds for bro intro cutscenes.
- Fixed bros on some vanilla presets failing to spawn or throwing errors.
- Added support for setting special, melee, and passive abilities via JSON.
- Requires RocketLib 2.5.0.

## v2.6.2
- Add handling for exceptions thrown while preloading bro assets.
- Fix handling array of special icons as multiple variants rather than a single variant with multiple specials.

## v2.6.1
- Add API methods for allowing other mods to see when a bro is being unlocked and register callbacks.

## v2.6.0
- BREAKING CHANGE: Moved gunSprite and sprite from beforeStart / afterStart to the Parameters
- Added CustomGrenade, CustomProjectile, and CustomSachelPack classes to make creating custom projectiles easier.
- Added option to specify multiple sprites, gunsprites, avatars, special icons, and cutscenes for a single bro.
- Fixed issue where audio clips couldn't be played multiple times simultaneously.
- Fixed custom hero prefabs being destroyed on level reload
- Removed BroMakerData.mod.json file.

## v2.5.0
- Added sounds method for SwordHero
- Added the 'virtual' tag to 'SwordHero.DeflectProjectiles'
- Removed the color tag in the mod name
- Fixed some errors inside 'ResourcesController'
- Fixed exception when preloading SpecialIcon sprites that are specified as an array.
- Fixed black trails when custom bros throw grenades.
- Improved error messages.

## v2.4.0
- Added options for:
  - Changing text color in cutscenes.
  - Adding animated sprites in cutscenes.
- Fixed textures loading with wrong TextureClampMode.
- Added check for if bros are too outdated for the current BroMaker version.

## v2.3.5
- Improved custom bros load time.
- Fixed custom bros spawning with incorrect textures on helicopters.

## v2.3.4
- Fixed custom bros being unable to climb vines in custom levels.
- Fixed custom bros not being able to respawn via parachute in certain levels.
- Fixed json only custom bros not having certain bug fixes applied to them.

## v2.3.3
- Fixed bro UI disappearing when changing scenes.
- Added option for disabling avatar flashing for custom bros.
- Fixed vanilla bros being visible for one frame when spawning as a custom bro.
- Added a function for bro developers to change special icons.
- Added a function for bro developers to create gibs.
- Fixed highfive bubble position for custom bros.

## v2.3.2
- Added option for bro developers to add custom Harmony Patches.
- Added option for bro developers to change special Icon material and spacing.
- Fixed custom bros having multiple InvulnerabilityFlash and WavyGrassEffector components.
- Load custom bro name from Json rather than using the filename.
- Fixed path not set when an ability or a hero is loaded through the mod file.

## v2.3.1
- Fixed mod options not displaying when 0 bros installed.
- Added parameters for changing special icon offset and spacing.
- Added list of incompatible mods for mods which require a newer BroMaker version.

## v2.3.0
- Added Abilities support.
- Change the location of the Storage Folder -> \Broforce\BroMaker_Storage\
- Fixed all of the warnings when presets are reloaded
- Added mods to loads custom objects
- Reworked UI
- Fixed Avatar being one pixel too high

## v2.2.2
- Fixed boondock bro being left behind when spawning a custom bro.

## v2.2.1
- Fix the mod breaking Arcade Mode

## v2.2.0
- Added custom bro cutscene support.
- Added custom bro IronBro support.
- Added option to replace special sprites for custom bros.
- Added option to display UI options for custom bros.
- Fixed bug with custom bros being unable to be killed by spikes, enter worm tunnels, pilot mechs, and pickup special ammo.
- Fixed wrong sprite showing up on end screen when custom bros died.
- Fixed default bros having their avatars overwritten by custom bros.
- Fixed custom bros being unable to use golden flex power.
- Fixed custom bros not showing up on helicopter when dropping in.
- Fixed invulnerability flash not working for custom bros.

## v2.1.0
- Fixed automatic spawning for custom bros
- Added option to enable / disable automatic spawning for specific bros
- Fix Halo and JetPackSprite Instantiation
- Halo has two presets: "Halo_Default" and "Halo_AlwaysShown" ;  Assign them with parameters "HaloType"
- Grenade and Projectiles assets can be loaded with the resource name.

## v2.0.2
- Health value is at 1 by default
- Move some settings to Settings.json

## v2.0.1
- Fix player bubble position

## v2.0.0
- Use preset to spawn a bro
- Can now spawn a custom bro with any other bro (was restraint to fix some issues)

## v1.0.6
- Added Missing save file button in editor
- Fix clone button

## v1.0.5
- Added an editor
- Added a Json file creator
- Rework the GUI
- Change/fix a various things

## v1.0.4
- Fix grenade doing self damage bug
- Now spawn with the projectiles and grenade of the current bro
- Enum in json: integers have been replace by strings
- Swap automatically with a given probability after a vanilla bro has spawn

## v1.0.3
- BroMaker dll is now seperate from the part which load the mod.
- Sort classes in namespaces
- Remove unused classes and namespace
- Can load custombro from JSON and XML

## v1.0.2
- Add WIP Sword Bro class

## v1.0.1
- Change the way of how it work
