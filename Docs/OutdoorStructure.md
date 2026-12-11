# Outdoor changes for December 1

- [x] Trim the outdoor NavMesh at Yunfan's porch. The 3.4 m wide cut excludes the inner 1.2 m of the deck footprint. The narrow outer landing lets the existing NPC doorway link reach the meadow. With scenes loaded in gameplay order, paths completed in both directions. Disabling the doorway link blocked the crossing.
- [x] Select the parked minecart at the side door to ride back for the keys. The XR Play Mode test rode both legs, checked both dismounts and confirmed boarding was available again at the maze.
- [x] Keep the side gate open until the player is 8 m away horizontally. The simulated XR test confirmed it stayed fully open 3 m inside. The gate animation test verified closing and relatching after walking away on either side.
- [x] Give the day sign and tool-return sign 0.75 m of extra navigation clearance on each side of their collider footprints. The baked navigation probes passed at both signs, along with the field-to-pen and pen-to-maze routes.

## December 10 house navigation

- [x] Keep one continuous outdoor NavMesh cutout around the house and across the front of the porch. Its world bounds are X −9 to +9 m and Z −8.25 to +7.5 m.
- [x] Clear the house NavMesh across the full porch, from the front wall to Z −8.25 m and from X −4.65 to +4.65 m. Both porch posts sit inside this opening, along with the ground between them.
- [x] Exclude the entire removable ground patch from the outdoor navigation bake. Its collider measures 12 m by 2 m.
- [x] Align the farm-facing edge to the screenshot. The baked edge measured Z −8.50 m at seven points, about 0.9 m beyond the front faces of both posts.
- [ ] Manually playtest NPC travel at the front door after adjusting the porch edge.
