# Renegade Racing level acceptance checks

Apply these checks to every level and to each level revision before handing it back.

- Compare the Unity Game view with the original SWF or supplied recording. Check for stray red or magenta pixels, rectangular sprite backings, and incorrect atlas crops at the grid and along the route. Preserve authored red artwork and the Flash turbo vignette where the source uses them.
- Verify the original coin size, spin, pickup sound, and visible pickup burst in Unity Play Mode. Drive or simulate real collider contact and check that each coin pays once, including after a race restart.
- Verify contact effects in Play Mode. Land a jump, hit the road with the chassis, and hit the level's authored props. Check that the particles and sounds use the original material or prop and play at the point of impact. Keep collision effects separate from recovery and turbo effects.

Record the checks performed and any unresolved visual or audio differences in the level diagnostics. Use the original ActionScript, XML, and art as the reference.

# Premium artwork approval gate

- The user rejected `RenegadeRacing_Premium_WorldMatched_VECTOR_v1`. Do not reactivate its Unity assets or importer. Drafts are archived outside Assets under `PremiumWorldMatched_Import/Rejected_UnityDraft`.
- Keep the pre-VECTOR premium artwork restored from checkpoint `c885be3`. Preserve the improved twelve original cars, all existing skins/IDs/prices/ownership, current garage UI and saves, Levels 1–24 and physics.
- Do not replace premium artwork again until suitable high-quality replacement illustrations are supplied and visually approved by the user. Simplified algorithmic vectors and enlarged low-resolution images are not acceptable replacements. Do not treat the rejected concept pack as final artwork.
- On 2026-11-19 the user granted provisional Unity staging approval ONLY for the fresh-v5 Desert Fang, Crimson Viper, Thunder Beast, Neon Phantom, Iron Scorpion, Shadow Drift and Gold Reaper illustrations and their six skins. Complete assembled menu previews and separate physics-preserving gameplay review are authorized for those seven. Production promotion requires the user's visual inspection of Unity flat-ground and steep-slope screenshots. Blaze Runner, Skybreaker and Titan Crusher replacements remain unapproved; retain their current working artwork. This limited staging approval does not approve the rejected VECTOR pack.
