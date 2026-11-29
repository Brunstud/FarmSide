Below are *User Stories* corresponding to features and programmable elements you can deliver in your game. As user stories, these are likely to change as we get feedback (in this case from you, the user advocates), so check back here for updates on rubric definitions as they evolve. So too, if there is a game feature you want to implement that requires work not reflected in these user stories, please reach out to the professor or teaching staff with your proposed story and we will account for how many points it may be worth.

The stories are divided into sections for easy navigation. There is no “critcal path” for this open-ended project.

### Interactables

* Physics Constraints: there is a physics object in the scene that demonstrates a constraint on its motion  
  * Constraint Content (3 constraints \= 1pts, 5 constraints \= 2pts, 8 constraints \= 3pts, 13 constraints \= 4pts): there are N physics constraints applied to objects with rigidbodies whose constraints are visible in the recorded video  
* Affordance by Poke: there are buttons or sliders that can be interacted with by a Poke Interactor on the player hands (Tutorial: [example](https://youtu.be/bts8VkDP_vU?si=4LZHQsulRsMa9_wG))  
  * Poke Verb Content (3 Poke Verbs \= 1pts, 5 Poke Verbs \= 2pts, 8 Poke Verbs \= 3pts, 13 Poke Verbs \= 4pts): there are N affordances triggered by an object being poked  
* Affordance by Rotation: there are affordances triggered by an object being tilted  
  * E.g. a doorknob is turned, a seed bottle is tilted so a seed pours out  
  * Tilt Verb Content (3 Tilt Verbs \= 1pts, 5 Tilt Verbs \= 2pts, 8 Tilt Verbs \= 3pts, 13 Tilt Verbs \= 4pts): there are N affordances triggered by an object being tilted  
* Affordance by Hitting: there are affordances triggered by a particular collider intersecting with particular objects. This may be either a Socket Interactor or a collider that doesn’t require the release of item and snapping it into place  
  * E.g. a witch stirs her ladle in the cauldron to create potions, a chef chops tomatoes, a dungeon crawler slots a key into a lock, a player moves their whole body into a goal-zone to win a level  
  * Hitbox Verb Content (3 Hitbox Verbs \= 1pts, 5 Hitbox Verbs \= 2pts, 8 Hitbox Verbs \= 3pts, 13 Hitbox Verbs \= 4pts): there are N affordances triggered by the player hitting an object they hold into a collider  
* Affordance by Prop Button (requires Grab Interactable): pressing a button on the controller creates an effect in the scene, but only when a certain Grab Interactable is held in the controller's corresponding hand  
  * Prop Verb Content (3 Prop Verbs \= 1pts, 5 Prop Verbs \= 2pts, 8 Prop Verbs \= 3pts, 13 Prop Verbs \= 4pts): there are N interactions that are only available when a certain Grab Interactable is held  
* Copier (1pts): an interaction dynamically instances new copies of an object with a physics rigidbody  
  * e.g. paper clips from stapler, projectiles from a cannon, copies of objects placed on copier machine

### Inventory

* Hotswap Modal (2pts): pressing a button on the Oculus controllers reveals a display "modal" of several items the player can choose between (e.g. by scrolling or by grabbing the items from the revealed palette). This "modal" should not be visible otherwise  
* Sortable Inventory (requires the Hotswap Modal story) (2pts): the inventory can be further expanded to show items not on the more quickly-accessed scroll. Items in this expanded inventory can be moved into a position on the more quickly-accessed Hotswap Modal  
* Bag of Holding (requires the Sortable Inventory) (2pts): there are objects in the environment that can be collected and appear in the Inventory. The player can also choose to drop the items from the inventory back into the world.  
* Spatial Inventory (requires the Sortable Inventory story) (2pts): every item in the inventory has its own position and size in the inventory. The player can grab and drag items from one location to another to rearrange and sort their inventory. There is a finite size to the inventory that challenges the player to manage the acquisition of items

### Juice

* Direct Feedback: when a player uses an affordance, the app provides feedback to the player that explicitly confirms their action  
  * Confirmation Content (2 feedbacks \= 1pts, 4 feedbacks \= 2pts, 7 feedbacks \= 3pts, 11 feedbacks \= 4pts, 16 feedbacks \= 5pts): there are N affordances that trigger audiovisual feedback  
* Ambient Highlighting: when a system state changes that the user must attend to, the app provides feedback to highlight the change. The change must be “ambient”; not immediately caused by a player input (that would be captured by the Direct Feedback story)  
  * Highlight Content (2 highlights \= 1pts, 4 highlights \= 2pts, 7 highlights \= 3pts, 11 highlights \= 4pts, 16 feedbacks \= 5pts): there are N ambient state changes that trigger audiovisual feedback  
* Multimodal Feedback (requires Direct Feedback or Ambient Highlighting) (2 modalities \= 1pt, 3 modalities \= 2pts, 5 modalities \= 3pts): there are N modalities used for expressing feedback to the player. The modality options include:  
  * Spatialized Sound Effects: a sound effect plays upon the event. It is spatially located to draw attention to what's changed  
  * Particle Bursts: a non-looping burst of particles is played upon the event.  It is spatially located to draw attention to what's changed  
  * Particle Emission Rate Tracking (requires a Temporal Dynamic story): the particle emission rate is set to match the growth rate of a resource  
  * Motion Eases: a script-driven motion eases in and out on an object to draw attention to what's changed  
  * Triggering Animations: an asset-bound unique non-looping animation is played upon the event  
* Expressive Face (2pts): there is a face in the environment whose eyes track the player's movements and reacts positively or negatively to the player's progress  
* Stylized Shaders:  
  * Outline Shaders (1pts): an outline vertex shader is applied to a material in the scene  
  * Toon Shaders (2pts): The diffuse and specular lighting is passed through some kind of stepped function to create hard lines between shadow and light to stylize the shading into something analogous to hand-drawn cartoons  
  * Solar Coaster (2pts): Motion is simulated from one end of a mesh strip by an offset on the UV coordinates of the texture map that increases over time  
  * Solar Blast (requires the Solar Coaster story) (2pts): A blast like effect is animated by scrolling the UV coordinates over a circular mesh  
  * UV Distortion (2pts): wiggling, flapping, or blobby jiggling is animated on a texture by scrolling a second noise texture and using the noise to displace the UV coordinates of the first texture

### Accessibility Options

* Audio Sliders: there are menu sliders available to decrease the volume of app audio  
  * E.g. a slider for music volume and sound volume. Or even further breaking up sound volume into Dialog, Combat, Navigation, Feedback, Attention sliders  
  * Audio Slider Content (2 sliders \= 2pts, 3 sliders \= 3pts, 5 sliders \= 4pts, 8 sliders \= 5pts): there are N sliders that change the volume of different elements in the Audio Mixer  
* Height Adjustment (2pts): there is a menu slider for manually correcting the height of a user  
* FOV Restriction Slider (requires FOV Restriction) (1pts): there is a menu option for enabling or turning up the automatic field-of-view restriction whenever the app moves the player without corresponding real-life movement  
* Rest Frame Options (requires Rest Frame Vehicle or Rest Frame Skybox) (1pts): there is an Options menu button for enabling more Rest Frame features to limit motion sickness even if it sacrifices verisimilitude  
* Colorblindness Outliner (requires Outline Shaders) (2pts): game critical elements (e.g. enemies, hazards, loot, other players) are outlined with contrasting colors distinguishable to at least 2 types of colorblindness such as: deuteranopia, protanopia, tritanopia, deuteranomaly, protonomaly  
* Outliner Sliders (2pts): there are separate sliders for each category of game critical elements (e.g. enemies, allies, loot) where players can pick outline colors that are most distinctive to their particular type of colorblindness  
* Colorblindness Filter Modes: there is a selectable option to enable a post-processing image filter that shifts and intensifies the colors of the final render to be legible to colorblind users  
  * Colorblindness Filters (1 filter \= 1pts, 3 filters \= 3pts, 5 filters \= 5pts): there are N filters corresponding to N different types of colorblindness (e.g. deuteranopia, protanopia, tritanopia, deuteranomaly, protonomaly)  
* High Contrast Mode (2pts): there is an option to increase the contrast of menus, signifiers, and other displays throughout the app  
* Simplified Text Mode Mode (2pts): there is an option to switch the display font for text in the app. Although many users benefit from the ambience established by stylized Display fonts like Nosferatu or a pixelated fonts, other users will be unable to read critical app information in such fonts. The toggle swaps Display fonts used in the scene to some more common text font (e.g. Gill Sans, Helvetica, Arial, etc)  
  * This can be done either through prefabs or by FindObjectsByType on text types and changing their .font property (e.g. [this discussion](https://discussions.unity.com/t/solved-how-to-change-the-font-for-every-text-object/565920))  
* Legible Text (requires Simplified Text Mode) (1pts): there is an option for changing the size of all text to a size readable to your user  
* Adjustable Tolerance: the conditions for some Combo Streaks, Mastery Thresholds, Error Catches, Sandbox Feedbacks, or Hitboxes (for Affordance by Hitting) are loosened depending on the desired difficulty players have specified  
  * Tolerance Sliders (1 margin slider \= 1pts, 3 margin sliders \= 2pts, 5 margin sliders \= 3pts, 8 margin sliders \= 4pts, 13 margin sliders \= 5pts): there are N sliders for setting the margin added to N mechanics’ conditions  
* Audio Delay Calibration (requires Music Scoring) (2 pts): there is an option for calibrating how much delay exists between the cue starting in engine and when it starts playing in the headphones, speakers, or other audio display. E.g. performance in a rhythm game with bluetooth headphones requires that the constant audio delay is tolerated

### Multiplayer

* Networked Objects: there are grabbable objects in a given scene. When grabbed and moved by one users those movements are visible to all other connected users  
  * Networked Object Content (1 Objects \= 1 pts, 3 Objects \= 2pts, 5 Objects \= 3pts, 8 Objects \= 4pts, 13 Objects \= 5pt, 21 Objects \= 5pts)  
* Networked Object Ownership (requires Networked Objects) (2pts): players can interact with the same networked object, with ownership transferred correctly between clients.  
* Matchmaking Lobby (2pts): there is a separate “lobby” scene with interactions for choosing to host a shared VR session or join another VR session  
* Selectable Lobbies (requires Matchmaking Lobby) (2pts): rather than joining an automatically shuffled lobby, players may choose from amongst local lobbies  
* Networked Avatars (2pts): each connected player has a visible avatar whose head and hand positions (including rotations) are synchronized across all clients.  
* Fullbody Avatars (requires Networked Avatars) (3pts): the networked head and hand tracking drives a full body rigged avatar  
* Avatar Selection (requires Networked Avatars) (2pts): users can choose the appearance of their avatar from a selection of prefabs and updates correctly between clients  
* Avatar Customization (requires Avatar Selection) (2pts): users can customize the elements of their avatar separately (e.g. hats, glasses, clothes, eyes, hairstyles, hair colors, etc.)  
* Avatar Sliders (requires Avatar Customization): users can scale the size, offset, color, or other numerical attributes of parts of their avatar  
  * Avatar Slider Content (1 slider \= 1pts, 3 sliders \= 2pts, 5 sliders \= 3pts, 8 sliders \= 4pts, 13 sliders \= 5pts): there are N sliders for avatar customization  
* Voice Chat/Communication (4pts): users can communicate through voice or text-based systems, with audio and text visibility varying based on their relative positions  
* Shared Resources (requires Player Resource) (2pts): there are resources shared between all users in the same lobby or just a subset marked as a “team”  
* Role-based Affordances (2pts): upon joining the lobby, players are assigned a role. Each role has a different set of affordances available to them  
  * E.g. a doctor role can heal teammates, an imposter role can eliminate other players

## Simulation

* Statted Instances: a prefab is scripted with Stat data that can increase or decrease with interactions or time (in other stories) called a "Stat". There must be some scripted callback or Update function that modifies the value of this member data. There must be some visual indication of the Stats, even if only evident over time or in a pop–up menu from interacting with the instance.  
  * E.g. a crop's "growth" Stat, a defense tower's "health" Stat, a vein of iron ore's "remaining material" Stat  
  * Prefab Content (3 Prefabs \= 1pts, 5 Prefabs \= 2pts, 8 Prefabs \= 3pts, 13 Prefabs \= 4pts, 21 Prefabs \= 5pts): there are N prefabs that have at least three Affordances or Spatial Dynamics effecting them. Your Contribution Summary must list each prefab you claim by name  
  * Stat Content (3 Stats \= 1pts, 5 Stats \= 2pts, 8 Stats \= 3pts, 13 Stats \= 4pts, 21 Stats \= 5pts): combining the count of Stats from each prefab, there are N Stats with distinct names. Your Contribution Summary must list each stat you claim by name  
* Player Resource: the player has their own data that can increase or decrease with events or time (in other stories) called a "Resource”,  
  * E.g. a survivor player's remaining "Health" resource, a farmer player's supplies of "Seed", "Wheat","Gold", etc. resources, a crafter's supplies of "Wood", "Stone", and "Metal" resources  
  * Resource Content (3 Resources \= 1pts, 5 Resources \= 2pts, 8 Resources \= 3pts, 13 Resources \= 4pts, 21 Resources \= 5pts, 34 Resources \= 6pts): there are N Resources visible in the submitted video  
* Resource Loss (requires Player Resource): a player can lose the game, terminating their playthrough and progress, by a certain resource hitting an undesirable cutoff value  
  * E.g. lifepoints hits 0, monster miasma hits 100%  
* Wild Instances (1pts): some Instances are generated randomly in the space when the app starts

### Instantiation

* Intermittent Instances (requires Wild Instances) (1pts): some instances are generated at random times during the experience  
* Death (requires Statted Instances) (1pts): there is a Stat for certain Instances that when it drops to zero, that Instance is Destroyed. E.g. a mob enemy's health drops to zero and despawns, a vein of iron ore is depleted of its "material remaining" and disappears  
* Loot Drop (requires Death and Resource Simulation) (2pts): upon removing an instance of a prefab, a new object is instantiated in its place

### Temporal Dynamics

* Passive Stat Gain (requires Statted Instances): a prefab uses Euler Integration so its Instances passively advance a Stat over time.  
  * E.g. a defense tower counts down a cooldown timer before firing again (decreasing its Cooldown stat), a bullet shoots across the screen (increasing its X stat), an engine burns up its coal reserves until it runs out (decreasing its Coal stat), a zombie shambles unerringly toward you (decreasing its Z stat)  
  * Passive Dynamics (3 dynamics \= 1pts, 5 dynamics \= 2pts, 8 dynamics \= 3pts, 13 dynamics \= 4pts)  
* Engined Dynamics (requires Statted Instances): a prefab has a rigidbody that has added custom forces that simulate over time  
  * Force Dynamics (3 forces \= 1pts, 5 forces \= 2pts, 8 forces \= 3pts, 13 forces \= 4pts): there are N forces simulating forces that are not provided by the engine defaults (e.g. no near-earth-surface gravity with *F=mg*)  
  * Force Interconnections (1 interconnections \= 1pts, 3 interconnections \= 2pts, 5 interconnections \= 3pts, 8 interconnections \= 4pts, 13 interconnections \= 5pts, 21 interconnections \= 6pts, 34 interconnections \= 7pts): the forces’ magnitudes are calculated dynamically drawing in the positions, stats, or resources each timestep. There are N interconnections between a force calculation and a stat, resource, or other object property. For the purposes of this tally, the x-y-z tuple of an object position counts as only one interconnection. All Vector3 data (e.g. scale, rotation, position, color) counts as only one interconnect

### Management Affordances

* Building Affordance (requires Statted Instances): through an interaction, the player can spawn Instances of their prefabs at locations they specify, perhaps in exchange for decreasing one of their Resources or just freely from their effort. Instances that can be spawned this way are referred to as “Buildings” in this rubric  
  * E.g. a farmer tills the soil to create a garden plot from bare ground (the interaction is the collision between a grabbable prop and a location’s collider), a mechanic builds a defense turret by expending their "Scrap" resource (the interaction is grabbing a miniature of the turret from a shelf where it grows in the player’s hand into a full-size turret. A new mini spawns on the shelf for the player to grab next time)  
  * Building Content (3 Affordances \= 1pts, 5 Affordances \= 2pts, 8 Affordances \= 3pts, 13 Affordances \= 4pts, 21 Affordances \= 5pts): there are N interactions available for instantiating N prefabs into the scene  
* Harvesting Affordance (requires Statted Instances and Player Resource): through a player interaction (e.g. a collision from a Grabbed tool), the player can gather a particular class of Instances, either Destroying it or reducing one of its Stats, in exchange for increasing a player Resource. E.g. a forager gathers some wild herbs (destroying the herb Instance but increasing the player's "Herbs" resource)  
  * Harvesting Content (3 Affordances \= 1pts, 5 Affordances \= 2pts, 8 Affordances \= 3pts, 13 Affordances \= 4pts): There are N prefabs that can be harvested with an observable effect  
* Caretaking Affordance (requires Statted Instances): through a player interaction, the player can boost an Instance's stats, perhaps in exchange for decreasing one of their Resources or just freely from their effort. E.g. a gardener waters a plant increasing its "Growth" stat, a mechanic repairs a defense tower increasing its "Health" stat in exchange for decreasing the player's "Scrap" resource  
  * Caretaking Content (3 Affordances \= 1pts, 5 Affordances \= 2pts, 8 Affordances \= 3pts, 13 Affordances \= 4pts): There are N prefabs that can be cared for with a visible change in stat  
* Shatter Affordance (requires Harvesting Affordance): through a player interaction, the player can replace one instance with a different instance that is able to be harvested. E.g. a farmer shatters the boulders filling their field into stones small enough to pick up, a crafter chops a tree into planks small enough to gather  
  * Shatter Content (3 Affordances \= 1pts, 5 Affordances \= 2pts, 8 Affordances \= 3pts, 13 Affordances \= 4pts): There are N prefabs that can be shattered into other harvestable prefabs  
* Crafting Affordance (requires Player Resource): through a player interaction, the player can exchange a decrease in some resource(s) for an increase in other resource(s). E.g. a survivor cooks monster meat and yak butter into an edible meal, a miner smelts iron ore plus coal into iron, a witch brews mugwort and wisteria blossoms into a potion, a player trades products in for gold, a shopper trades gold for raw materials  
  * Crafting Content (3 recipes \= 1pts, 5 recipes \= 2pts, 8 recipes \= 3pts, 13 recipes \= 4pts, 21 recipes \= 5pts): there are N exchange interactions available through different player interactions 

### Spatial Dynamics

* Collisions: a prefab has a script triggered when Instances of particular prefabs collide with it. One instance is Destroyed and the other has its Stats changed.  
  * E.g. a bullet hits a zombie (Destroying the bullet instance and decreasing the zombie's "health" Stat), a "customer" instances walk into a rollercoaster Building instance (Destroying the "customer" instance and increasing the rollercoaster's "population" Stat), the wood planks carried on a conveyor belt arrive at a "lathe" to be shaped (the planks disappear into the machine, Destroying those instances, and increasing the Lathe instance's "raw wood" Stat), an icy blast freezes an enemy invader (the blast is Destroyed and the invader instance's "speed" stat decreases)  
  * Collision Dynamic Content (3 collision scripts \= 1pts, 5 collision scripts \= 2pts, 8 collision scripts \= 3pts, 13 collision scripts \= 4pts)  
* Timed Spawning (requires Passive Stat Gain): the Instance’s passively advancing stat resets after it clears a threshold. Upon reset a new Instance of a particular prefab is spawned next to this Instance  
  * Spawning Dynamic Content (3 spawners \= 1pts, 5 spawners \= 2pts, 8 spawners \= 3pts, 13 spawners \= 4pts)  
* Neighbor Dynamics (requires Building Affordance and Temporal Dynamics): Buildings built on neighboring positions of the grid have regularly recurring interactions where both of their stats are changed, e.g. a generator exchanges power with a machine it's powering (increasing the Machine instance's Power stat and decreasing the Generator instance's Power stat), a sprinkler waters the seedlings around it (increasing the seedling Instances' "Growth" stat and decreasing the sprinkler Instance's "Water" stat), a drill-machine mines the iron ore around it (decreasing the drill Instance's "Power" stat and increasing its "Iron" stat while decreasing the vein Instance's "remaining material" stat)  
  * Neighbor Dynamic Content (3 interacting pairs \= 1pts, 5 interacting pairs \= 2pts, 8 interacting pairs \= 3pts, 13 interacting pairs \= 4pts, 21 interacting pairs \= 5pts): There are N pairs of prefabs that interact when their instances are in neighboring positions on the grid. For the purposes of this story, an interaction may not count as both a Collision Interaction and Neighbor Interaction  
* Foundation Buildings (requires Building Affordance): building an Instance of one prefab on a particular location first requires that an Instance of a different prefab is already built there. E.g. a seed cannot be planted without a tilled plot  
  * Foundation Content (3 foundation building \= 1pts, 5 foundation building \= 2pts, 8 foundation building \= 3pts, 13 foundation building \= 4pts): there are N prefabs that are required to be built on a location before another prefab may be built there

### Motion Schemes

* FOV Restriction (1pts): the field of view (FOV) narrows when moving to limit the amount of apparent vection and decrease the visual-vestibular conflict that triggers motion sickness  
* Constant Velocity Motion Scheme (1pts): a transition to a new location is performed as a constantly velocity motion in a straight line  
* Rest-frame Skybox (1pts): the skybox is fixed to the real-world tracking coordinate frame, not the player’s object. Only when the player moves their real-life feet or turns their real-life head, do they see a different part of the skybox  
* Rest-frame Vehicle (2pts): a rest frame is added that is fixed with respect to the real-world tracking coordinate frame. No matter where the player’s object moves in the scene, this rest frame stays fixed. However when the player walks around their real-life room or turns their head, they will see a different part of the rest frame  
  * E.g. an intergalactic pilot always has the dashboard and portholes of their starship visible no matter where they fly  
* Rest-frame Dots (1pts)  
* Teleportation (1pts): the player can move through the scene by pointing to where they want to teleport. There is a visualization previewing where the player would land  
* Portals (1pts): (requires the Teleportation feature) Instead of pointing and clicking to teleport, the player may teleport by interacting with a portal object whose texture shows the view from a distant point. [Hint Links to an external site.](https://medium.com/@tmaurodot/creating-a-portal-system-in-unity-f25954537c00): add a Camera to the scene and use the "Target Texture" property to send its view to a texture you put on an object to be your "portal"

### Game Intelligence

* Path Following (2pts): an instance of an object follows a path (other than a straight line) pre-defined by the designer, E.g. the delivery man walks from town to your mailbox, cooked dishes slide out to the restaurant's front of house for customers to eat  
* Path Planning (requires Path Following) (3pts): the path the instance follows is dynamically planned around buildings using a planning algorithm  
* Built Paths (extends Path Following and Building Affordance) (2pts): the player can build "pathway" buildings on the grid. Other instances flow down these "pathway" buildings.  
  * E.g. a conveyor belt moves coal and iron through a factory, a road moves cars through a simulated city, rail tracks move trains between workshops, a path moves customers between rollercoasters  
* Planning down Pathways (requires Built Paths and Path Planning) (2pts): the path is planned only along pathway buildings  
* Population Resource with Pathing (requires Path Planning) (3pts): a population of instances represents a player’s resource. When the player acquires more resource, more instances of the population are spawned. When the player consumes that resource, the instances path themselves to the point of use and despawn.  
  * E.g. a king commands citizens to work at a workshop (the “citizens” instances path themselves to the “workshop” building for a Caretaking-type interaction that increases the workshops “workers” stat but temporarily Destroys those “citizen” instances)  
* Visible Flag (requires Path Following) (2pts): the instance reacts to a condition about player actions by throwing a Boolean flag. This flag changes its pathing behavior  
  * Flag Content (2 flags \= 1 pts, 4 flags \= 2pts, 8 flags \= 3pts): there are N flags with a visible or audible cue triggered when the player’s behavior throws the flag. A variable cannot be counted as both a Flag for the purposes of this story and a Stat for the purposes of Stat Content

## Meta-loop Content

### Learning Curve

* Pop-up Tutorials: when a player first encounters a new affordance or spatial dynamic, a textual signifier pops up spatially located next to the new mechanic's object that explains how the new mechanic works.  
  * Pop-up Content (3 pop-ups \= 1pts, 5 pop-ups \= 2pts, 8 pop-ups \= 3pts, 13 pop-ups \= 4pts, 21 pop-ups \= 5pts): there are N pop-up messages that appear with the first occurrence of a newly available affordance to the user  
* Tutorial Progression (1pts): the experience starts with none of the core loop affordances available/visible and then reveals them one by one alongside explanatory text that teaches the player how to use them  
* Mastery Thresholding: certain content (e.g. objects, affordances, prefabs, resources, dynamics, scenes) is not shown to the player until a certain Threshold criterion is met. At this point the new content may appear (e.g. the prefabs start spawning, the resource UI becomes fully visible, the affordances become available, the door to the new scene opens)  
  * E.g. a gardener waters a crop 30 times (to full maturity) and unlocks the ability to plant automated sprinklers. A gold miner hordes enough gold (1000 gold) to host a dragon which introduces the ability to produce fires for smelting. Mario makes it through a Thwomp-infested corridor which opens access to the next room where he discovers a mini boss. A survivor outlasts a wave of zombies and graduates to the next level with a new ice-based defensive plant and a new armored version of the zombies. A chef makes enough cookies and money to hire bakers to make cookies automatically  
  * Threshold Content (2 thresholds \= 2pts, 3 thresholds \= 3pts, 5 thresholds \= 4pts, 8 thresholds \= 5pts, 13 thresholds \= 6pts, 21 thresholds \= 7pts) there are N distinct game state conditions that trigger the release of new content (e.g. affordances, displays)  
* Error Tolerant Lessons: when the player attempts an interaction that isn’t currently possible, the game gives feedback that it recognized their intent but communicates why their intended result does not currently work and how they may achieve it  
  * E.g. the player performs the interaction to craft a cinnamon roll without any “cinnamon” resource, and a tutorial message pops up explaining why this failed. Or the animation of each ingredient going in and the recipe list getting checked off halts at the point of mixing in cinnamon and a puff of smoke explodes in the chef’s face. Or a “dubious roll” prefab is spawned instead of a cinnamon roll with the description “it doesn’t have enough cinnamon”  
  * Error Content (3 catches \= 1pts, 5 catches \= 2pts, 8 catches \= 3pts, 13 catches \= 4pts, 21 catches \= 5pts) there are N catches with distinct feedback instructions  
* Thresholds on the Horizon (requires Mastery Thresholding): after one threshold is completed the next threshold to overcome is revealed to the player.  
  * Lure Content (3 lures \= 1pts, 5 lures \= 2pts, 8 lures \= 3pts, 13 lures \= 4pts): There are N visible indicator “lures” prompting the next goal to target. The lure must only become visible after a previous threshold is cleared  
* Progress Scoreboard (requires Mastery Thresholding) (1pt): a visual element in the scene displays how many thresholds have been cleared and how many remain to win the game or clear the level or otherwise hit some benchmark.  
* Music Scoring (requires Mastery Thresholding) (1pts): there is a musical cue that changes when the game progresses into a new phase  
* Combo Streak (requires Player Resource): performing an interaction at the precise time, angle, or location increases a “combo” resource, whereas missing one of these interactions’ narrow time windows, tight location windows, or otherwise making an error will reset the “combo” resource to zero.  
  * Combo Judge (2pts): There is a mechanism for judging performance landing within some defined window that qualifies for furthering the combo streak  
  * Combo Challenge Content (1 sequence \= 1pts, 2 sequences \= 2pts, 3 sequences \= 3pts, 5 sequences \= 4pts, 8 sequences \= 5pts, 13 sequences \= 6pts): there are N sequences of defined time-limited space-bound interactions the player must hit in a row to accrue Combo  
    * E.g. rhythm-game arrows falling over time, fighters’ technique combos requiring a quick succession of set moves, style brawlers’ combos for over-the-top finishes  
* Chart Import (requires Statted Instances or Combo Challenge Content) (2pts): a single scene can rearrange its challenges (e.g. hazard-like Instances and/or required combo sequences) based on JSON files that chart the challenges’ locations and other properties

### Unlocks

* Sandbox Feedback (requires Mastery Thresholding): when a new prefab, resource, or affordance is unlocked there is a safe showcase of the new system. The system must accept player inputs, recognize player development, and then provide reinforcing feedback with effects or text tied to the action you wish to reinforce.  
  * E.g. upon purchasing the watering can from the shop, the shopkeeper lets the player water the store potted plant which blooms. Upon unlocking the double jump, there is a collectible star at a high place that can only be reached by double jumping  
  * Sandbox Content (1 sandbox \= 1pts, 2 sandboxes \= 2pts, 3 sandboxes \= 3pts, 5 sandboxes \= 4pts, 8 sandboxes \= 5pts, 13 sandboxes \= 6pts): there are N sandbox challenges with feedback (after corresponding Thresholds). The feedback is only triggered when the player reaches the target game state. A particular condition check cannot count towards both “Sandbox Feedback” and “Mastery Threshold”  
* Unlock Reveal (requires Mastery Thresholding): after clearing the threshold for the new prefabs/resources (referred to as “the mechanic” in this rubric item) but before their individual UI components (resource displays, prefab instances, signifiers, spatial maps) pop up (including any tutorial pop-up messages), the new mechanic is introduced to the player with text that establishes its interface metaphor(s).  
  * E.g. after clearing a level and unlocking a new defense tower a card splashes onto the screen announcing the unlock saying “Snow Pea \- this plant freezes zombies in their tracks\!”  
  * Reveal Content (2 Reveals \= 1pt, 3 Reveals \= 2pts, 5 Reveals \= 3pts, 8 Reveals \= 4pts, 13 Reveals \= 5pts, 21 Reveals \= 6pts): there are N reveals recognized with some introduction to the revealed content’s interface metaphor  
* Secrets (1pts): through a hidden affordance, a script triggers to remove an obstruction or otherwise cause new content to appear  
   

### Level Up

* Level Transitions (requires Mastery Thresholding): there are multiple scene “levels” the player can move through with a significant transition. There must be a visible UI element at the end of the previous level that tallies what progress was made (e.g. Player Resource, Thresholds, Instance creation/destruction) and what progress is carried over to the new level versus reset.  
  * Level Content (2 Scenes \= 1pt, 3 Scenes \= 2pts, 5 Scenes \= 3pts, 8 Scenes \= 4pts): there are N scenes. Scenes are distinct in having a different subset of all affordances available  
* Branching Routes (requires Level Transition) (2pts): on the level-up screen there is an interaction available to choose between two different levels to play next  
* Door Affordance (requires Level Transitions) (1pt): there is an affordance for the player to choose to advance to the next scene  
* Level Liquidation (requires Leveling) (2pts): the reset progress (e.g. resources and lost prefabs) are counted up and converted into some advantage (e.g. a resource, item, stock of objects) that the player gets to carry over into the next level. There is a visible animation that tallies up this conversion  
  * e.g. after a click, the unused ore count drops to zero and their equivalent converted gold bumps up. The cows all gather into one spot and turn into raw energy  
* Objectives Ranking (requires Leveling) (2pts): the accrued progress is used to calculate a final ranking assessing player performance in the level.  
  * E.g. the “combo” resource, “point total” resource, and “stamina remaining” resource are tallied up and set cutoffs are used to assign an S, A, B, C, or D rank.  
* Achievements: there are certain conditions continuously checked by script that, when the player finally clears, triggers an “Achievement Trophy” to appear somewhere in the scene.   
  * E.g. getting more than a million “gold” resource, reaching the end of a particular Progression Path, finding a hidden easter egg  
  * Achievement Content (1 Achievement \= 1pts, 3 Achievements \= 2pts, 5 Achievements \= 3pts, 8 Achievements \= 4pts, 13 Achievements \= 5pts)  
* Procedural Generation (2pts): the objects initialized into the scene are distributed according to a semi-random algorithm  
  * E.g. hand designed “patches” are stamped into the grid randomly drawing from a list of patches, random walks lay down Pathway buildings and other buildings are randomly spawned along the paths  
* Looped Level (1pts): there is some content in the scene that wraps back around after running out

### Pausing

* Restart Option (1pts): an affordance is available for restarting the challenge from some defined safe recovery point  
* Quit Option (1pts): an affordance is available for quitting the game  
* Inter-session Saves (requires Restart Option) (3pts): the state of the game (for example, any subset of Resources, Instances, Stats, or Progressions) are saved between sessions. There is a UI button to reload the saved game  
* Idle Progress (requires the Inter-session Saves story) (2pts): upon reloading the game, any time-based dynamics (such as the Resource Simulation story) are updated as if the game had been progressing the whole time the player was away

## Exploration

1. Invisible Writing (2 points): there is text whose fragment shader makes it invisible unless viewed at a specific angle  
2. Blacklight (extends Invisible Writing) (2 points): instead of depending on the angle to the viewer, the Invisible Writing depends on the angle to the direction a specific Blacklight prop is pointing.  
3. Handmirror (1 points): there is a movable prop (e.g. with a Grab Interactable) that reflects the scene in front of it. The image must be reversed left-to-right  
   1. e.g. so that you can have a hint written in reversed writing that needs the handmirror to decode  
   2. [Hint](https://youtu.be/4v3eAhuleI0?si=UngzwI-TUj6yxjVO): you may add a Camera as a child of your Handmirror object and use the "Target Texture" property to send its image to your mirror. Connect the camera to a RenderTexture  
4. Magnifying Glass (1 points): there is a prop with a Grab Interactable that magnifies the scene in front of you (see Hint above on Handmirror)  
5. Angle-dependent Sound Filtering (2 points): the spatial sounds sound different according to the direction they are from the player using a Head-related Transfer Function. The angle-dependent sound is demonstrated in the video by turning the headset in different directions relative to the spatial sound source. The recording software must capture the left and right sound channels separately

## Collaboration

### On Github

* Code Review (2 reviews \= 1pts, 3 reviews \= 2pts, 5 reviews \= 3pts, 8 reviews \= 4pts): a teammate had code in a different branch and submits a pull request to add their code to the main branch. Before approving the merge you leave comments on things you'd like to see changed. One pull request with at least two comments from you counts as one "review" for this rubric  
* Revising Code from Feedback (2 revisions \= 1pts, 3 revisions \= 2pts, 5 revisions \= 3pts, 8 revisions \= 4pts): Before merging your side branch into the main branch, a teammate reviewed your code and left comments. You then incorporated at least one of those requested changes before merging into the main branch. One merge counts as one "revision" for this rubric  
* Merge Conflict Management (1 deconflicts \= 1pts, 2 deconflicts \= 2pts, 3 deconflicts \= 3pts): when merging two branches you manually corrected which lines from each branch should make it to the final branch. Merging two branches together as a whole counts as one "deconflict" for this rubric

### On Docs

* Design Rescoping (2pts): after some time working on this project you and your team needed to strategically refocus the scope of your project onto different features. You left at least three comments or revisions to the design documents. To demonstrate this in your video, open the doc's edit version history (clock icon) and show three different timestamps with your name on them, or open the doc's Comment history (text bubble icon) and show three comments with your name on them. These icons are in the upper left of the Google Doc editor.  
* Code Documentation (2pts): 