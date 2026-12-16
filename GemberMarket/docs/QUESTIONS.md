# Open questions

Design questions the GDD leaves open for the MVP. Each open one has the default the build brief uses until the designer decides; `BUILD_BRIEF.md` marks the places with **[Qn]**. When one is answered, write the answer under it, update the brief, and mark it **Decided**.

**Q1–Q19, Q21, Q35 and Q41 are decided (2026-12-15), Q67 and Q68 (2026-12-16).** Q20 (from M0), Q22–Q25 (from S1), Q30–Q34 (from W1), Q36–Q40 (from S2), Q45–Q49 (from W2), Q50–Q55 (from S3), Q60–Q66 (from W3) and Q69–Q71 (from W3b) are open. Q26–Q29, Q42–Q44 and Q56–Q59 were left unused while the two tracks ran side by side; new ones start at Q72.

## Scope review, 2026-12-15
The designer moved three things from the MVP to the next phase: the whole region in 3D with the smooth street-to-map zoom, fatigue errors, and the hero assets other than the e-van, roll cage and store front. The council stays in the MVP. The brief's §12 lists everything that comes later. The designer welcomes challenges to MVP scope: propose moving something to a later phase here rather than building it.

## Review of the brief, 2026-12-15
The designer reviewed the second draft. Changes made in the brief:
1. **Force majeure** is judged by a what-if: accepted if the van would have made the slot without the unforeseeable incidents, instead of on the delay's largest cause (which rejected the brief's own example). §6.11.
2. **Bringing an order forward** now has a rule: it counts as delivering the order but is paid as it sells, so the chain carries the spoilage risk (designer's choice). One payment rule covers on-time, early and extra deliveries. §6.6.
3. **The allocation budget** covers `Advance`'s hot paths only; appending events may allocate. §9.8.
4. **Splitting a delay by cause** averages over every order of the factors (a Shapley split), so no factor absorbs the overlap. §5.4.
5. **The control room** learns of incidents from the news radio or a driver's call-in, whichever comes first; live traffic data is a later contracted service (designer's choice). §6.4.
6. **Scope:** a crude first playable (S3) comes straight after the day simulation, before the bots are tuned, and the designer's verdict on it is a gate. The old S3–S5 became S4–S6. §10.

## Q1. Who decides how much each store gets?
**Decided (2026-12-15).** Owners order; the player decides when and how it arrives. Delivering more than ordered is allowed only if the store has room to store it. If extra perishables can't be sold, the owner blames you and doesn't pay for them. Extra goods are paid once they sell (part of the Q3 answer).

## Q2. Where does the depot's stock come from in the MVP?
**Decided (2026-12-15).** The player orders depot stock per line; it arrives after a fixed lead time at a fixed purchase price, with no supplier limits. Fun but not required: the stock arrives on a large supplier truck from off the map. The brief makes that a stretch goal for S2.

## Q3. What does the MVP score?
**Decided (2026-12-15).** A running balance, with no game over. Stores pay wholesale for goods they accept (ordered goods on delivery, extra goods once sold); the chain pays for depot stock, wages, fuel and vehicle day rates. No bankruptcy, loans, lease or buy in the MVP.

## Q4. When does a driver find out about an accident?
**Decided (2026-12-15).** Through a news agency: accidents on the news radio every 15 minutes, general traffic in an hourly advisory. Rookies listen to music and only get the hourly advisory; veterans listen to the quarter-hourly news radio. The brief adds that a driver also finds out on reaching the queue.

## Q5. Which parts of Staff are in the MVP?
**Decided (2026-12-15).** As proposed: the four archetypes, known roads, route notes, trust and fatigue are in. Driver suggestions only if S5 has time. Team leads, planners, vacancies, the career ladder, probation and policies are out.

## Q6. Can an owner leave the chain in the MVP?
Default was: no. Low goodwill shows as warnings and messages only, and makes the owner less willing to grant a later slot.
**Decided (2026-12-15).** Owners don't leave. Goodwill counts in every scenario's goals, so it has bite.

## Q7. What counts as "travel time" on the live label?
The GDD shows normal travel time and expected delay separately, "so players learn traffic patterns".
Default was: as in the canvas prototype, travel time is the free-flow time and delay is everything above it, rush hour included, with the causes on hover. The alternative is to count the usual rush hour as normal and show only the unusual part as delay.
**Decided (2026-12-15).** The default: rush hour counts as delay. That's how players learn the patterns.

## Q8. How long is each scenario, and what are its goals?
Default was: the day counts in the brief's scenario table (§7.3). Goals are written per scenario as a balance target plus a service target, for example "end the heatwave week above € X with no empty drink shelves". The numbers are set in S3 once the bots have been run.
**Decided (2026-12-15).** The default: the day counts in the brief's table, and goals per scenario as a balance target, a service target and a goodwill target, set in S4 once the bots have run.

## Q9. The MVP region
Default was: the canvas prototype's town (old town with canal and Centrum, the park, Oosterwijk, the ring road, the depot and mega mall to the south), widened with a motorway, a provincial road, one or two villages and an out-of-town store, to give up to six store sites and the motorway-against-shortcut choice. The Centrum neighbourhood is also the mood-test block and the MVP's only 3D area. Store and village names beyond the canvas's are placeholders.
**Decided (2026-12-15).** The default, on one condition: the motorway-or-shortcut choice must be genuinely balanced, or it's decoration. The brief adds a guardrail test for it (§9.4).

## Q10. A seventh scenario for the wear-out question
The GDD asks whether manual planning wears out at around six stores, but none of its six scenarios has six stores.
Default was: add "Six stores": six stores, ambient and chilled, the full MVP fleet, an ordinary week.
**Decided (2026-12-15).** Add "Six stores": it's the only scenario that tests the wear-out question.

## Q11. Does weather affect traffic in the MVP?
Default was: no. Weather drives demand only (the heatwave). Snow and storms on the roads come later.
**Decided (2026-12-15).** The default: weather drives demand only.

## Q12. Return flows
Deposit bottles and empty roll cages are in the GDD but not in the MVP list.
Default was: out of the MVP.
**Decided (2026-12-15).** The default: out of the MVP.

## Q13. Charging electric vans
Default was: an electric trip longer than the range can't be planned, and a van charges at the depot between trips, at a rate in `balance.json`.
**Decided (2026-12-15).** The default.

## Q14. Night deliveries
The city-centre owner "keeps asking for night deliveries", but quiet-delivery certification is a later technology.
Default was: in the MVP the requests arrive as messages only; night deliveries can't be planned.
**Decided (2026-12-15).** The default: messages only.

## Q15. Warehouse staff
The GDD has warehouse staff whose loading time shows on the timeline.
Default was: not modelled in the MVP. Loading takes a fixed number of minutes per roll cage.
**Decided (2026-12-15).** The default: not modelled; a fixed loading time per roll cage.

## Q16. Fatigue errors in the MVP
**Decided (2026-12-15).** Moved to the next phase. In the MVP fatigue is a meter that slows unloading above a threshold.

## Q17. Does the control room see an accident before the drivers do?
The answer to Q4 sets what drivers hear. The GDD has auto-pause on accidents and "ask the driver to reroute" as an intervention.
Default was: yes. The player's map shows an incident the moment it starts, so telling a rookie about it before the hourly advisory is the reroute intervention's main use. The alternative is that the player also learns from the news radio, 0–15 minutes later.
**Decided (2026-12-15).** No. The control room hears the news radio and its own drivers' call-ins, whichever comes first. Live traffic data, with incidents on the map the moment they start, is a later contracted service. So the radio matters strategically: warning the drivers who only hear the hourly advisory is the key move, and who you put on the road decides how much there is to warn.

## Q18. Should a missed slot cost money?
With a balance (Q3), money is the number players watch. A missed slot costs money only when the delivery is refused; an empty shelf costs the store sales but costs the chain only goodwill.
Default was: no penalty in the MVP. Goodwill counts through scenario goals and owners' willingness to grant later slots. If bots or playtests show players ignoring empty shelves because they don't hurt the balance, add a penalty per missed slot, set per store in content (a service agreement).
**Decided (2026-12-15).** No penalty. Goodwill in the scenario goals (Q6) is the lighter way to make empty shelves hurt. Revisit only if bots or playtests show players ignoring empty shelves.

## Q19. Can unpaid stock crowd out what a store needs?
Raised by the designer after the review. Early and extra stock take room that the day's ordered goods may need: toilet paper filling the space the cola needs.
**Decided (2026-12-15).** Both a cap and a fallback:
- A delivery fills today's order first, then tomorrow's (an early delivery counts against tomorrow's order, in full or in part), and only the rest is extra.
- Extra stock of a line is capped at half a day of that line's forecast (`balance.json`), within free room.
- When ordered goods still don't fit, the store throws out unpaid stock to make room, extra before early, oldest first. It is never paid, the chain takes the loss, and the owner blames you. Paid stock is never thrown out.

## Q20. How fast does time run in the street view?
Raised in M0. At 1× the clock runs 1.5 game minutes per real second (the canvas's pace). A van at 30 km/h then covers about 750 m per real second, and the whole Centrum neighbourhood is about 500 m across: in the street view it would cross the neighbourhood in under a second. The canvas hides this because its van is a loop, not the simulation's.
Default: the street view has its own pace. Opening it drops the clock to street speed (about 3 game seconds per real second, so a van moves at a believable pace), and the usual speed controls work from there; going back to the map restores the speed you had. Speed is presentation only, so outcomes don't change. The cost is that watching the street makes the morning pass slowly; the auto-pauses still fire. W3 runs the scripted feed at this pace and J1 adds the switch. The alternative is to keep the clock and compress distances in 3D, which breaks the map's metres and the frame buffer's positions.
Affects W3 and J1, and how S3's flat map feels at 1×.

**Default applied (2026-12-15)** in W3: the street and its capture run at 3× (`game/world/street.json`, `pace`); see Q61.

## Q21. Is a straight canal right for the mood-test block?
Raised in M0. The Centrum neighbourhood in `region.json` is a regular grid: a straight canal, straight quays, rectangular blocks. It follows the canvas, and maps support bends, so the canal and its quays can curve.
Default: keep the grid for S1 and W1; before W3, give the Gembergracht and its quays a gentle curve and break up the blocks' lines so the street view looks like an old town, not a plan. Tell me if you'd rather have it now, or keep the canal straight.

**Decided (2026-12-15):** no, and now rather than before W3. "European centers are seldom straight, so I expect concentric irregular circles etc." and "Or at least not straight.", with Delft and Breda as references: an old town longer north–south inside an irregular moat, canals that curve, streets that leave the market at uneven angles, a park inside the moat. The Centrum neighbourhood is redrawn that way (PROGRESS.md, M0), from `tools/maps/centrum.py`.

## Q22. Can a driver take a road they don't know?
Raised in S1. The GDD says experience adds city streets and back roads to what a driver knows, but not what happens on the rest.
Default: they can, as with a satnav, but route choice counts those roads at 1.5 × their time (`balance.json`), so drivers stick to what they know unless the gain is large. A rookie who knows only the motorway, the main roads and the depot's street still reaches every store. The alternative, forbidding unknown roads, makes the roster matter more but can leave a rookie unable to reach a store at all.
Affects route choice from S1 on, and how much a driver's experience is worth.

## Q23. When does a driver hear the radio?
Raised in S1. Q4's answer says who listens to what, not when.
Default: only while driving, in the van. A driver who leaves the depot at 08:20 missed the 08:15 news, and only the control room's warning (S3) or the 09:00 advisory reaches them; if they then drive into the queue, the delay is `DriverUninformed`. The hourly advisory airs on both stations, so a news listener hears both at the hour. An advisory that leaves out an incident the listener knew of tells them it has cleared; that's how music listeners learn it.
Affects S1's drivers and S3's warnings: how often warning a driver at the depot is worth it.

## Q24. How far does an accident's queue reach, and when does a driver see it?
Raised in S1. Default: the queue covers the accident's road for 800 m either way, in whole segments, at 3 × the normal time (6 × on the accident's own segment); numbers in `balance.json`. A driver sees it on driving onto it, not from the junction before, so an uninformed driver always loses some time in it before turning off at its end. Seeing it, they radio it in, and from then on the control room knows too (Q17).
Affects how much an accident costs an uninformed driver, and S2's call-ins.

## Q25. Is a detour's extra time the incident's fault?
Raised in S1. A delay is split by cause over the roads driven: time beyond free flow on each segment. A driver who turns off for an accident drives further, but the extra distance isn't delay on any segment, so in S1 it carries no cause.
Default: S2 judges a late delivery against the plan with the what-if test the brief already uses for force majeure: drive the trip again without the incident; the difference is the incident's (or `DriverUninformed`'s, when they could have known). The per-segment split stays for the label's "+ 9 min delay".
Affects S2's causes and the review's numbers.

## Q30. Should the side streets get buildings?
Raised in W1. The map has lots on both quays, round the Grote Markt and along the Singel. The side streets (Oosterstraat, Zuiderstraat, Molenstraat, Kerkstraat and the steegjes) have none, so the blocks between the Buitenkade and the Singel are open gardens and the overview looks thin for an old town.
Default: W1 builds only the map's lots and fills the gardens with trees. Before W3, add lots along the side streets in `tools/maps/centrum.py` (most could be `terrace` or `shopWithHomes`); the kit builds them with no code change.

## Q31. A gate at every moat crossing?
Raised in W1. The map has no gates, so the world puts one wherever a street crosses the old town's outline: four, at the Ooster-, Zuider-, Molen- and Kerkpoort, all alike. Delft has one gate left, Breda one.
Default: all four, alike. If only some should stand, or one should be a landmark, the map needs a way to say so (a gate flag on a node, a track contract change).

## Q32. Flat or humped bridges?
Raised in W1. Bridges are found where a street crosses water and are drawn level with the street, on brick arches. Dutch canal bridges are often humped, but the map and the frame buffer have no heights, so a van would drive through the hump.
Default: flat. Humped bridges need a deck height along the segment that both tracks use; a later phase if wanted.

## Q33. Morning or afternoon light?
Raised in W1. The deliveries happen in the morning, when the sun is in the east, but the store's front faces west-north-west and would be in shade. W1 uses a low afternoon sun from the west-south-west so the store and most fronts in the three views are lit.
Default: the afternoon sun, fixed. W3 could move the sun with the clock, at the cost of a shaded store front in the morning.

**Partly answered (2026-12-15):** a moving sun is wanted eventually, as a full day and night, summer and winter cycle on the 24-hour clock with street lanterns, but not in the MVP (BUILD_BRIEF §12). So the MVP keeps a fixed sun; the afternoon sun stands until the designer says otherwise.

## Q34. A landmark on the Grote Markt?
Raised in W1. The market is lined with shops with homes; Dutch market squares usually have a church or a town hall. The map's lot kinds have no landmark.
Default: no landmark in the MVP. If wanted, a lot kind such as `church` or `townHall` (a contract change) and a Blender hero asset or a kit rule for it.

## Q35. Is Baseline worth planning by hand?
Raised in S2. Baseline's two stores, GemberMarket Oosterwijk and the Megamall, are a few minutes from the depot: the naive bot's whole day is one trip of under an hour and about 6 km, it never comes near a slot's end, and the balance grows by about € 1,600 in three days. The rules work, but there is little to plan, and S3's play test (the gate) uses Baseline.
Default: before S3, swap the Megamall for **Noordijk** (13–17 minutes out by the Noordweg, with the Ringweg's rush hour on the way, slot 08:00–12:00), so one van must choose between both stores in one trip or two, and the route and the hour matter. Margins and goals are tuned in S4 as planned.
Affects S3's play test.

**Decided (2026-12-15):** swap them. Baseline is now GemberMarket Oosterwijk and Noordijk, with the depot stocked for three days of their demand, as before (cola 90, crisps 54, toilet paper 30 cases). The naive bot's day becomes one trip of about an hour with the Noordweg's rush hour in it, arriving at Noordijk a few minutes before its slot opens; it ends three days at € 10,280–10,490 (seeds 1–8) instead of about € 11,600. The store-rule tests keep the Megamall in a test scenario of their own.

## Q36. How do owners order?
Raised in S2. Each owner orders, for each line, enough for 1.5 days of their own forecast less the stock they expect to hold when it comes, times their personality's forecast factor (the over-orderer 1.3), rounded. If the orders for a temperature class would overfill the room, they are scaled down to fit, except the over-orderer's. Day 1's order is placed as if the day before.
Default: as built, numbers in `balance.json`. Affects how much there is to deliver and how often the backroom is the limit.

## Q37. Is a busy day busy all day?
Raised in S2. Demand's noise is one draw per store, line and day (±30 %); within the day, demand follows the profile and is rounded by a draw per 15-minute block. So a busy day is busy from opening to closing, and an empty shelf by evening is a sign of it.
Default: per day. The alternative, noise per block, gives a jumpier day in which busy and quiet blocks cancel out.

## Q38. When is a missed slot the player's fault?
Raised in S2. A missed slot costs goodwill only when it was foreseeable. S2 approximates the what-if test of §6.11: the miss is unforeseeable when the unforeseeable parts of the trip's delay (accidents, the trip's variation) add up to at least the lateness, and always foreseeable when the plan itself arrived after the slot.
Default: this approximation until S6, which drives the trip again without the unforeseeable incidents for force majeure and can use the same answer here.

## Q39. Where does a driver take the break?
Raised in S2. Drivers break for 45 minutes after 4.5 hours of driving, at the first junction after that, so a break can come one segment late. The break counts as shift time, not driving time. The planner puts the breaks into its estimates and rejects a plan with more than 9 hours' driving for a driver.
Default: as built.

## Q40. Does a waiting driver hear the radio?
Raised in S2. S1 had drivers hear their station only while driving. In S2 they also hear it while waiting for a slot and on a break (in the cab), but not while loading or unloading.
Default: as built.

## Q41. The supplier truck in a later phase?
Raised in S2. The stretch goal of S2 (§6.6): depot stock arrives on a truck from the motorway, through the same traffic, and can be late with the cause `SupplierTruckLate`. S2 didn't build it; depot stock appears at 04:00 after its lead time. It adds one cause and a truck on the map, and doesn't change any decision the player makes in the MVP's scenarios.
Default: move it to the later phases (§12). If wanted in the MVP, S4 can add it with the Six stores scenario.

**Decided (2026-12-15):** not for the MVP; moved to the later phases (BUILD_BRIEF §12). What it adds is that the truck can be held up in traffic, which shortens the time the player has to get its goods out to the stores.

## Q45. How many roll cages does the e-van carry?
Raised in W2. The e-van is modelled as a short-wheelbase high-roof van, 4.96 m long, 2.02 m wide and 2.45 m tall (the brief says about 4.5–5 m), so roll containers (0.72 × 0.81 × 1.70 m) stand upright inside. Its 2.8 m hold takes five: four ahead of the rear wheel arches, two abreast, and one between them.
Default: five roll cages for the e-van in `balance.json` when S2 sets capacities. If the balance wants another number, change the van in `tools/blender/e_van.py` (its hold's constants) rather than let the picture disagree with the numbers.
Affects S2's e-van capacity and how many cages W3 wheels out.

**Default applied (2026-12-15),** when W2 was merged with S2: `vehicleTypes.json` gives the e-van five roll cages, up from S1's four.

## Q46. Where is the store's door, and do deliveries use it?
Raised in W2. The store front is a kit of modules that fits any lot width: end pilasters, display bays stretched to fill the front, one door bay with a canopy, the name and the mark over the door, and a hanging sign at one end. The map doesn't say where a store's entrance is.
Default: the door bay sits in the middle of the front (with an odd number of bays, half a bay left of it, or right on a mirrored building), the hanging sign at the left end (right when mirrored), and deliveries go in through the customer entrance, as in most old-town supermarkets. If a store should have its entrance at one end, or a separate goods door, the kit needs a rule for it, or the map a marker on the lot (a contract change).

## Q47. Should the placeholder vehicles look like GemberMarket's?
Raised in W2. The van, chilled van and truck are CC0 placeholders from Kenney's Car Kit in the kit's own colours: a blue van, and one green box van for both the chilled van (smaller) and the truck (larger). So the chilled van reads as a small box truck, and only the e-van wears the livery.
Default: leave them as they are until a later phase models them in Blender (BUILD_BRIEF §12). A cheap step meanwhile, if wanted: tint them in Godot with a livery material, so the fleet reads as GemberMarket's on the map.

## Q48. Where should the depot be shown?
Raised in W2. The depot's lot is in Gemberhaven, about 1.2 km south of the old town, outside the built area (Centrum plus 120 m). W2 places the depot placeholder on its real lot, with a paved yard and the fleet at its loading doors, but the business park and Havenweg around it aren't built, so it stands on open meadow.
Default: leave it so; building the region beyond the old town is a later phase (BUILD_BRIEF §12). The `depot` view shows the asset only.

## Q49. How far do the e-van's doors open at a store?
Raised in W2. The rear doors open to any angle up to 260°, where they fold along the sides. The delivery view opens them to 100°, standing out behind the van, which reads best from the street camera; vans in narrow streets often fold them flat to keep out of the way.
Default: about 100° when W3 animates a delivery, 260° only where a placement asks for it (as at the depot).

**Default applied (2026-12-15)** in W3: when the feed opens the doors, the kerb-side door swings to 100° over 2.5 s and the traffic-side one folds back to 260°, out of the narrow street (`street.json`, `delivery`; Q63).

## Q50. How fast does the planning view's clock run?
Raised in S3. The planning view runs at 1× = 1.5 game minutes a real second (§8.1's default), with pause, 2× and 4× (`balance.json`, `clock`). Baseline's morning, from 05:00 to Tom's return at about 08:20, takes about 2¼ minutes at 1× and 35 seconds at 4×; once every trip is back the player ends the day, which runs the rest of it at once. The clock starts at 1× when the day starts and pauses itself on the session's auto-pauses (a reported incident).
Default: as built. If waiting is dull, the cheap additions are a faster speed (8×) or "run to the next thing that happens". Q20 (the street view's pace) is separate.

## Q51. What does a new trip start with, and can its vehicle change?
Raised in S3. "New trip" makes a trip for the vehicle and driver picked beside the button, leaving when the earliest slot of the scenario's stores opens (07:30 in Baseline). The session has no command to change a trip's vehicle, so the panel offers none: delete the trip and make another.
Default: as built. A `SetVehicle` command is small if the designer wants it (S5, with drag and drop).

## Q52. Should the map show traffic while planning?
Raised in S3. While the day runs the map colours the roads from the frame buffer (orange slow, red jammed): the simulation's truth, as the brief's map does. In the plan phase it shows no traffic, because the only traffic there is for later in the day is the simulation's future, which the player mustn't see. The planner's estimates already include the rush hours the control room knows.
Default: no colours while planning. The alternative is to colour the roads with the control room's typical expectation for the selected trip's departure, which tells the player where the rush hour is.

## Q53. Is "Load today's order" too much help?
Raised in S3. Each stop has a button that sets its loads to the store's open order for today, line by line. It only fills the numbers; the player still picks the stores, their order, the departure and anything early or extra.
Default: keep it; typing every order by hand for every stop is busywork, not planning. If the designer finds it takes a decision away, remove the button.

## Q54. Can the player change the auto-pauses?
Raised in S3. The session pauses when the control room learns of an incident (its default auto-pause). The planning view shows why it paused and waits for a speed button. There is no auto-pause setting in the view yet; `SetAutoPause` exists for S5.
Default: as built until S5's settings (§8.7).

## Q55. Names or ids in the day report's shelf table?
Raised in S3. The day report (S2's `DayReport`) lists shelves by store and line id (`noordijk`, `toilet-paper`); the planning view shows it as is, while the failures and the log use names.
Default: switch the shelf table to names in S5, when the report becomes a real screen. Cheap to do earlier if it reads badly.

## Q60. Which way does the street camera look?
Raised in W3. The brief's street camera matches the canvas, pitched about 46° and turned about −20°. On the Buitenkade that looks at the backs of the store's row: the store front faces the canal to the west, so W1's `quay-store` view already turned to −150°.
Default: the follow camera keeps the canvas's pitch (46°) but turns to −150° in the mood test, so the van stops in front of the store with its doors towards the camera (`game/world/street.json`, `follow`). The other views keep their own angles. For J1, the follow camera could keep −20° on the open road and turn to face the store front when a van stops, or the player could turn it (Q and E); tell me which you'd like.
Affects W3's capture and J1's follow camera.

## Q61. How fast does the street run in the capture?
Raised in W3. Q20's default runs the street view at about 3 game seconds per real second. The van spends four minutes at the store, so at that pace a delivery takes 80 real seconds to watch.
Default: live play and the capture both run at 3× (`street.json`: `pace` and `capture.pace`), so the capture shows the pace the game will have. The cages are wheeled at walking pace in game time, so each one takes about 4 real seconds to go in. Faster paces (`--capture` reads `capture.pace`) make the traffic look hurried before they make the delivery feel quick.
Affects Q20 and how long a delivery holds the player's eye in J1.

## Q62. Should there be cars in the old town in the morning?
Raised in W3. Centrum's streets are closed from 07:00 to 11:00 to everything but small zero-emission vehicles (`region.json`), so a strict reading leaves only the vans, bicycles and people in the old town in the morning.
Default: a few decorative cars still drive there, read as residents, taxis and permit holders, at about a third of the cars a city street would have (`kit/traffic.json`, `carShare`); cyclists make up the rest. Without them nothing in the old town makes the van brake or wait. The alternative is no cars inside the moat until 11:00, with only cyclists to queue behind.
Affects how busy the mood-test block looks.

## Q63. Where does a van stop at a store, and what does the traffic behind it do?
Raised in W3. The Buitenkade by the store is one lane, one way, 2.75 m wide, with no loading bay on the map. The van stops for about four minutes.
Default: the van pulls over 1.5 m towards the store, so its kerb-side wheels stand on the wide pavement; the rear door on the traffic side folds back along the van and the kerb-side one stands open at 100° (Q49). Traffic squeezes past a parked van at walking pace (8 km/h) where it fits with a quarter of a metre to spare on each side (`kit/traffic.json`); on the Buitenkade only a bicycle fits, so cars keep out of the van's lane from when it comes near until it leaves, turning off at the junction before it, and cyclists ride past. Traffic never makes the van later (golden rule 2). The alternatives are a loading bay marked on the lot (a map change), or cars queuing behind the van for its whole stop, which looks like a jam the simulation doesn't know about.
Affects how a delivery looks in J1, and whether S-track routing should know that a stopped van closes a one-lane street (it doesn't now).

## Q64. Does the street view smooth the van's motion ahead of the frame buffer?
Raised in W3. The scripted feed gives a van's moves in advance, so the world draws the van along a smooth curve through the ends of its moves: it brakes before a stop and pulls away after it, and is exactly where the feed says at the end of each move. The live frame buffer (J1) gives only where the van is now.
Default: W3 smooths through the scripted moves. For J1, either the frame buffer also carries the end of the van's current move (a contract change, small), or the street view runs a fraction of a second behind the simulation so it can see the next frame. The first is cleaner; the second needs no contract change.
Affects J1 and the track contract.

## Q65. Move to a later phase: what the living street leaves out
Raised in W3. To keep the mood test to one block, W3 leaves out, and proposes for a later phase (BUILD_BRIEF §12): shoppers going in and out of the store (pedestrians only walk the pavements), and people on the Grote Markt's square; parked cars and bicycles along the quays; traffic lights and pedestrian crossings (the old town has none on the map, and people walk round corners but never cross a street); cars turning into lots and side streets that aren't on the map; delivery sounds, the van's indicators when pulling out, and a second crew member; the e-van's cab door opening; decorative traffic beyond the built neighbourhood (it enters and leaves at the selection's edge); and level of detail for the overview's 300 movers. Tell me if any of them should come back into the MVP.

## Q66. How busy should the decorative traffic be, against the feed's densities?
Raised in W3. The frame buffer gives each segment a density (0 to 1, bumper to bumper) and a speed factor. The scripted feed asks for densities (0.4 to 0.6 on the Parkweg and the Ringweg) that a lane can only hold well below its speed: cars keeping their headway at 35 km/h fill about a third of a lane. Without traffic lights (Q65) the street's junctions let one path across at a time, so at those densities queues grew back from every junction, crawled at walking pace, and the feed's van, which drives at the feed's speed, caught up with them.
Default: a lane holds at most 40% of what cars keeping their headway can hold at the segment's speed (`kit/traffic.json`, `flowShare`), and no more come in at an entry than the lane should hold. The street now shows about 300 cars and cyclists at once instead of about 700; queues still form at the busy junctions. As a safety net, traffic just ahead of a van goes first at a junction, and a van that still catches up with a queue pushes it on, never through it (`TrafficSim`, `Clearway`). The alternatives are traffic lights at the main junctions (a later phase) or a feed whose densities match its speeds (S-track).
Affects how busy the mood test looks, and the frame buffer's meaning of density for J1.

## Q67. How realistic should the street look?
**Decided (2026-12-16).** After W3 the designer said: "The look is not bad, but I am just wondering if it would have even more atmosphere if the look would be slightly more realistic - selling the model train look even more." And: "Yes, realistic looking models. It doesn't literally have to be in an attic, the day/night/summer/winter cycle should still be there, but it should be as if someone put a model train set outside, essentially."
So the street now looks like a photograph of a well-made, realistic model layout standing outside in daylight: moulded surfaces (brick, tiles, setts, flock, foam trees, resin water), die-cast vehicles, painted figures, under the real sun and sky, through a macro lens focused on the subject. It is not a more realistic town, and there's no room, baseboard or indoor light; the light still comes from the sun alone, so day, night and the seasons can change it. W3b built it (`PROGRESS.md`, W3b; BUILD_BRIEF §8.4).
This moves away from the GDD's "readable and slightly toy-like rather than photorealistic" and "the miniature look comes mainly from rendering, not asset detail" (Visual direction): the detail now comes from procedural materials as well as from the rendering. Readability still comes first: the vans stay the brightest, cleanest things in the street, and the labels stay legible. The designer's Claude Doc, the master copy of the GDD, may want updating to say so; `docs/GDD.md` stays a snapshot until it's replaced.
On the stills (2026-12-16) the designer said: "In general, I like the new look better, but I'd like to see it in motion", and on the high views, which lose the fine relief: "For high up we'll have the map view." The verdict in motion is still to come.

## Q68. Do the people walk, or stand like figures on a layout?
**Decided (2026-12-16).** The designer: "Also, the people should walk around, not standing still." The people keep walking (and cyclists pedalling) as in W3, although they now look like painted model figures (W3b): the layout is a living one, not a frozen scene.

## Q69. How strong should the model photograph's depth of field be?
Raised in W3b. The street camera treats the town as an H0 model (1 : 87) and focuses on the point it looks at; how shallow the focus is sets how small the town looks, and how much of a wide view stays sharp. Godot's physical camera blurs less than a real lens at the same f-number, so the numbers are in Godot's terms.
Default: f/3.2 at 50 m from the subject, opening up in proportion to the distance (`Centrum.tscn`, `StreetCamera`: `FNumber`, `ReferenceDistance`, `ApertureOpening`), so a close view keeps the van, the store front and the pavement sharp and blurs the far quay, and the overview blurs its edges like a photo of a whole layout. Stronger blur sells the model more but costs readability at the edges of a wide view; tell me if you'd like it shallower or deeper. J1 will need the same choice for the follow camera.
Affects every street view, the capture and the frame time: the lens's wide blur is most of W3b's extra cost on the software renderer (`PROGRESS.md`, W3b, Verified); a lower bokeh quality is a cheap fallback for weaker PCs, at a coarser blur.

## Q70. What do night and winter look like on an outdoor layout?
Raised in W3b. The materials carry no light, shadow or time of day, and the sky is a physical one that follows the sun, so a low or setting sun already works (`evening-check`). Nothing yet changes with the time or season.
Default: in a later phase, the sun's direction, colour and energy follow the game's clock; at night the street lamps, shop windows and vehicles' lights come on; in winter the flock turns drier and browner and the trees thinner (per area greens in `kit/streets.json`), without snow. The alternative is snow as on a model layout (white flock and "snow powder" on roofs and the ground), which reads well but would need its own pass over every material. Tell me which.
Affects a later phase's day/night and season cycle.

## Q71. Move to a later phase: layout details W3b leaves out
Raised in W3b. To keep the look pass to materials, W3b leaves out, and proposes for a later phase (BUILD_BRIEF §12): static grass tufts, bushes and hedges along walls and quays; weeds between setts and at wall feet; ivy and window boxes; figures in more than one pose (standing, sitting, talking in groups) and shoppers by the store; cars with mirrors, wheel arches and number plates; a reflection of the town in the resin water (screen-space reflections only catch what's on screen); and wet weather (a glossier street after rain). Tell me if any of them should come into the MVP.
