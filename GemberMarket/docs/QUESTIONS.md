# Open questions

Design questions the GDD leaves open for the MVP. Each open one has the default the build brief uses until the designer decides; `BUILD_BRIEF.md` marks the places with **[Qn]**. When one is answered, write the answer under it, update the brief, and mark it **Decided**.

**Q1–Q19, Q21, Q35 and Q41 are decided (2026-12-15).** Q20 (from M0), Q22–Q25 (from S1), Q31–Q33 (from W1; Q30 and Q34 were answered by W1.1), Q36–Q40 (from S2), Q45–Q49 (from W2) and Q50–Q55 (from S3) are open. Q26–Q29 and Q42–Q44 were left unused while the two tracks ran side by side; Q50–Q60 are S3's and Q61–Q67 W1.1's (Q61, Q63 and Q67 decided); W3's start at Q68.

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

**Superseded (2026-12-21) by Q60:** with no orders there is nothing to make room for. A delivery takes what fits in the free room; the rest stays on the van and goes back to the depot.

## Q20. How fast does time run in the street view?
Raised in M0. At 1× the clock runs 1.5 game minutes per real second (the canvas's pace). A van at 30 km/h then covers about 750 m per real second, and the whole Centrum neighbourhood is about 500 m across: in the street view it would cross the neighbourhood in under a second. The canvas hides this because its van is a loop, not the simulation's.
Default: the street view has its own pace. Opening it drops the clock to street speed (about 3 game seconds per real second, so a van moves at a believable pace), and the usual speed controls work from there; going back to the map restores the speed you had. Speed is presentation only, so outcomes don't change. The cost is that watching the street makes the morning pass slowly; the auto-pauses still fire. W3 runs the scripted feed at this pace and J1 adds the switch. The alternative is to keep the clock and compress distances in 3D, which breaks the map's metres and the frame buffer's positions.
Affects W3 and J1, and how S3's flat map feels at 1×.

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
**Done (2026-12-22, W1.1):** every side street and steegje has houses, and the blocks behind them have gardens, sheds and courtyards.

## Q31. A gate at every moat crossing?
Raised in W1. The map has no gates, so the world puts one wherever a street crosses the old town's outline: four, at the Ooster-, Zuider-, Molen- and Kerkpoort, all alike. Delft has one gate left, Breda one.
Default: all four, alike. If only some should stand, or one should be a landmark, the map needs a way to say so (a gate flag on a node, a track contract change).
**Overtaken (2026-12-22, W1.1):** the redrawn town (Q67) has room for one gate, the Molenpoort. The world still finds it from the map: a gate stands where a street leaves the old town for a bridge with enough grass in between.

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
**Done as a default (2026-12-22, W1.1):** a church and a town hall stand on the Grote Markt. They are scenery built by kit rules on an ordinary lot (`landmarks` in `game/world/sizes.json`), so the map format is unchanged. Say so if you'd rather not have them.

## Q35. Is Baseline worth planning by hand?
Raised in S2. Baseline's two stores, GemberMarket Oosterwijk and the Megamall, are a few minutes from the depot: the naive bot's whole day is one trip of under an hour and about 6 km, it never comes near a slot's end, and the balance grows by about € 1,600 in three days. The rules work, but there is little to plan, and S3's play test (the gate) uses Baseline.
Default: before S3, swap the Megamall for **Noordijk** (13–17 minutes out by the Noordweg, with the Ringweg's rush hour on the way, slot 08:00–12:00), so one van must choose between both stores in one trip or two, and the route and the hour matter. Margins and goals are tuned in S4 as planned.
Affects S3's play test.

**Decided (2026-12-15):** swap them. Baseline is now GemberMarket Oosterwijk and Noordijk, with the depot stocked for three days of their demand, as before (cola 90, crisps 54, toilet paper 30 cases). The naive bot's day becomes one trip of about an hour with the Noordweg's rush hour in it, arriving at Noordijk a few minutes before its slot opens; it ends three days at € 10,280–10,490 (seeds 1–8) instead of about € 11,600. The store-rule tests keep the Megamall in a test scenario of their own.

## Q36. How do owners order?
Raised in S2. Each owner orders, for each line, enough for 1.5 days of their own forecast less the stock they expect to hold when it comes, times their personality's forecast factor (the over-orderer 1.3), rounded. If the orders for a temperature class would overfill the room, they are scaled down to fit, except the over-orderer's. Day 1's order is placed as if the day before.
Default: as built, numbers in `balance.json`. Affects how much there is to deliver and how often the backroom is the limit.

**Superseded (2026-12-21) by Q60:** owners no longer order.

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

## Q50. How fast does the planning view's clock run?
Raised in S3. The planning view runs at 1× = 1.5 game minutes a real second (§8.1's default), with pause, 2× and 4× (`balance.json`, `clock`). Baseline's morning, from 05:00 to Tom's return at about 08:20, takes about 2¼ minutes at 1× and 35 seconds at 4×; once every trip is back the player ends the day, which runs the rest of it at once. The clock starts at 1× when the day starts and pauses itself on the session's auto-pauses (a reported incident).
Default: as built. If waiting is dull, the cheap additions are a faster speed (8×) or "run to the next thing that happens". Q20 (the street view's pace) is separate.

**Decided (2026-12-21),** after the designer's first play ("Needing to wait from 5:00 to 7:20 when the van starts to run is not very interesting"): fast-forward quiet time. While the day runs and every trip is planned or back, the clock runs at `clock.quietSpeed` (12×, 18 game minutes a real second, or the player's speed if faster) and lands on the next trip's loading; with every trip back it runs on to the day's end. Auto-pauses still stop it. Baseline's morning now takes about 7 seconds at 1×. From S3.1's second slice a store's call stops it too.

## Q51. What does a new trip start with, and can its vehicle change?
Raised in S3. "New trip" makes a trip for the vehicle and driver picked beside the button, leaving when the earliest slot of the scenario's stores opens (07:30 in Baseline). The session has no command to change a trip's vehicle, so the panel offers none: delete the trip and make another.
Default: as built. A `SetVehicle` command is small if the designer wants it (S5, with drag and drop).

## Q52. Should the map show traffic while planning?
Raised in S3. While the day runs the map colours the roads from the frame buffer (orange slow, red jammed): the simulation's truth, as the brief's map does. In the plan phase it shows no traffic, because the only traffic there is for later in the day is the simulation's future, which the player mustn't see. The planner's estimates already include the rush hours the control room knows.
Default: no colours while planning. The alternative is to colour the roads with the control room's typical expectation for the selected trip's departure, which tells the player where the rush hour is.

## Q53. Is "Load today's order" too much help?
Raised in S3. Each stop has a button that sets its loads to the store's open order for today, line by line. It only fills the numbers; the player still picks the stores, their order, the departure and anything early or extra.
Default: keep it; typing every order by hand for every stop is busywork, not planning. If the designer finds it takes a decision away, remove the button.

**Superseded (2026-12-21) by Q60:** with no orders the button fills a stop with the week's average sales instead.

## Q54. Can the player change the auto-pauses?
Raised in S3. The session pauses when the control room learns of an incident (its default auto-pause). The planning view shows why it paused and waits for a speed button. There is no auto-pause setting in the view yet; `SetAutoPause` exists for S5.
Default: as built until S5's settings (§8.7).

## Q55. Names or ids in the day report's shelf table?
Raised in S3. The day report (S2's `DayReport`) lists shelves by store and line id (`noordijk`, `toilet-paper`); the planning view shows it as is, while the failures and the log use names.
Default: switch the shelf table to names in S5, when the report becomes a real screen. Cheap to do earlier if it reads badly.

## Q56. What does the control room see of the stores while the day runs?
Raised at S3's first play (2026-12-21): the stores give no feedback during the day, so once the van is back there is nothing to watch. The view already knew each store's stock; the side panel stopped showing the stores once the day started. The GDD lists real sales data from the tills among the later technologies, and live counters come close to it.
**Decided (2026-12-21):** live stock and owners' calls. Each store shows its stock per line, ticking down with every 15-minute block, what it sold today, and when it runs out at the forecast's pace; the owner phones when a line will run out before closing, which pauses the clock by default. S3.1, slice 2. The till-data technology will have to offer more than these counters when it comes (better forecasts, for one).

## Q57. Can the player send goods during the day?
Raised at S3's first play: a store that runs short can't be helped until the next day. Every trip command is refused once the day starts, and a store refuses goods after its last slot (Oosterwijk 10:30, Noordijk 12:00).
**Decided (2026-12-21):** yes. While the day runs the player can plan a new trip for an idle van and driver and send it; a store that phoned about a line takes that delivery outside its slots, until its receiving hours end. S3.1, slice 3. What such a trip costs is Q59.

## Q58. How does Baseline become a challenge?
Raised at S3's first play: the default plan (a trip, both stores, "Load today's order") is enough on all three days, despite the toilet paper selling out; the van never drove the Ringweg, so traffic never mattered.
Measured: the naive bot plays that default plan. On seed 1 it hits all six slots in three days with one failure (Noordijk's toilet paper shelf empty from 13:30 on day 3: 2 lost sales, −2.3 goodwill). The van uses 2 to 5 of its 8 cages, the slots are 3 to 4 hours wide, the stores start with a day's stock and owners order 1.5 days ahead. The route depot → Oosterwijk → Noordijk crosses the Ringweg without driving along it (Zuidweg, Parklaan, Noorderlaan, Noordweg). And the region is small: the worst rush hour found adds about 10 minutes (Westerbroek → Noordijk at 08:00, 24 minutes against 14 free-flowing), so traffic matters only against slots measured in tens of minutes.
**Decided (2026-12-21):** a week instead of three days; stores placed so the routes meet the Ringweg's rush hour; tighter slots; thinner store stocks; an announced demand event. S3.1, slice 4, tuned by sweeping hundreds of seeds headless: the naive bot should fail on most of them, and a bot that loads extra and tops up after calls should do clearly better.
Still open, the stores. Candidates measured at 08:00 with Tom and Kevin: depot → Westerbroek 13 minutes (the Ringweg at level 3, or round by the Rijksweg); depot → XL 8 to 10 minutes (the Ringweg at level 3 for Kevin, the Rijksweg for Tom); Westerbroek → Noordijk 24 minutes (the Ringweg at level 3); XL → Noordijk 12 minutes (the Rijksweg and Oosterdijk).
Default until slice 4: Westerbroek and Noordijk, the two villages on either side of town, joined by the Ringweg.

## Q59. Is a trip during the day too cheap?
Raised while planning S3.1: drivers are paid 8 hours whether they drive them or not, and extra ambient stock is paid only as it sells. So a second trip costs only its kilometres (a few euros), and loading extra costs nothing but backroom room. With slice 3's trips during the day, the winning play could become "always load extra, top up after every call".
Default: leave the costs as they are and see in slice 4's seed sweep whether the topping-up bot wins too easily. If it does, candidates are a fee per call-out delivery, unsold extra stock coming back with a handling cost, or drivers paid by the hour.
Q60 answers part of it: with stores paying as goods sell, sending too much costs holding, room and spoiled chilled goods.

## Q60. Orders, or sales figures to forecast from?
Raised by the designer on 2026-12-21, after S3's first play: "Instead of the orders, the player gets how many items are sold yesterday, how many are sold average over the week, and whether there's any known upcoming modifiers (It's christmas! Meat sales will likely be up!), as well as how much is in stock now and how much more stock this supermarket can take. So it's no longer a fill the arbitrary demand, but an educated guess of how many will be sold."
**Decided (2026-12-21):**
- Owners stop ordering. They keep their goodwill and how strongly they react (the personality's goodwill factor); the over-orderer's ordering goes.
- Each store shows, per line: its stock, the room left per temperature class, yesterday's sales, the last 7 days' average, the same weekday last week, and a sold-out marker ("sold out 13:30"), since a day with an empty shelf understates demand.
- Announced modifiers are words with a rough size in a few steps (a bit, well, far up): "Market day in Noordijk on Saturday: toilet paper and cola well up." The player guesses the number.
- The store pays for goods as they sell. Unsold stock belongs to the chain: it costs holding each day, takes the store's room, and chilled goods spoil at the chain's cost. Sending too little loses sales and goodwill.
- A stop's button fills its loads with the week's average sales, as a starting point to adjust.
- The scenario's first week of sales comes from the demand model's own draws for the days before day 1.
- Gone: orders, early and extra stock and their rules (Q19, Q36), short deliveries, and the spoilage causes that blame an order (`OwnerOverOrder`, `EarlyDelivery`, `OverDelivery`). The GDD's technology "real sales data from the tills" loses its point; the designer's Claude Doc is the place to change that.
S3.1, slice 2.

## Q61. What is the 3D world a model of?
Raised while improving the world's look (W1.1).
**Decided (2026-12-22):** an outdoor model-train village, like a miniature park or a garden railway: a model, standing outside in real daylight, not a room-sized layout under lamps and not a real town. The designer's references are photographs of model railway layouts. So: slightly toned model colours, foam trees, crisp low sun, a shallow band of focus. For the GDD's Visual direction; the designer's document is the place to change that.

## Q62. Are the village and the city part of the game?
Raised in W1.1. The demo shows three sizes built with the same kit: a village (69 lots), the region's Centrum as the town (605 lots) and a city (about 1,130 lots). The village and the city are maps of their own under `game/world/maps/`, only for the demo; the game never loads them.
Default: demo only. They could become the shape of later regions, with size as part of a region's difficulty.

## Q63. How neat may a city be?
Raised by the designer on 2026-12-22 about the first city, a half moon of concentric canals: "The half circle does look too neat, that is not how a normal city looks", and "no city stops exactly in a concentric circle like that. There are always suburbs, or places which stop early."
**Decided (2026-12-22):** a crooked old core, districts that each have their own street direction, and an edge that frays: suburbs on some sides, fields that reach the ring road on others, villages and ribbons of houses along the roads out. `tools/maps/city.py` draws it. The designer then found the town, still two rings of canals round a market, "a bit... eh" from above, so it was redrawn too: Q67.

## Q64. Generated maps or drawn ones?
Raised by the designer on 2026-12-22: "Procedurally generated map (more replay value) or bespoke fixed map (more control over these kinds of oddities)?"
Proposal: both, in layers. The MVP and the scenarios keep one drawn map, as the GDD says: balance needs a map that holds still. A later region is a drawn skeleton (water, main roads, where the stores and depot are) with the streets and houses generated from a seed, as the demo's city is, and accepted only if checks pass: every store reachable, more than one route to each, travel times inside a range. In a logistics game demand, traffic and events bring more replay than a new street plan does.
Default: the drawn map; generation stays a tool for drawing.

## Q65. Do the market stalls follow the calendar?
Raised in W1.1. There are stalls on the squares, always. The game has market days that raise demand (Q60's example: "Market day in Noordijk on Saturday").
Default: always there. From J1 the stalls could stand only on market days, so the street shows why sales go up; the same goes for a decorated street before Christmas.

## Q66. A tour of the whole region in 3D?
Raised by the designer on 2026-12-22: is it worth designing the whole MVP map now, for a longer demo of a van that starts at a hub and stops at a town, the mega mall, a city and a village or two before it returns?
The region's map already has the roads, the depot, the Megamall, the Centrum, Oosterwijk, the XL and both villages; a city is the one stop it doesn't have. What is missing in 3D is what stands beside those roads: outside the Centrum there are about ten lots. The brief puts the whole region in 3D after the MVP (§12) and gates it on W3's verdict.
Proposal: don't redraw the map, dress the route. First W3, so that one van drives, brakes and unloads convincingly in the town. Then the tour depot, Megamall, Centrum, Noordijk, Westerbroek and back, with houses generated from the map's own neighbourhoods and only the surroundings of the route built. A city stop would change the game's map and its balance, so decide that apart.
**Decided (2026-12-22):** the designer would "love to have a video of the van touring the entire area, stopping at different supermarkets". It is made by building only what the camera sees, in five steps, each its own pull request with a clip to judge: (1) the van drives from the depot into the town and delivers; (2) other cars, cyclists and people; (3) streets and houses for the planned places on the way, with the stores' back doors and loading areas (Q71); (4) the country in between; (5) the tour itself. Steps 1 to 4 are built (PROGRESS.md, W3.1 to W3.4).

## Q67. What makes the town a town and not a small city?
Raised by the designer on 2026-12-22, about the first redraw of the town: "be careful that the town and city don't look too much alike", and "Perhaps make it a straight-edged canal instead of a moat or something?"
**Decided (2026-12-22):** the town has a small, low old centre (about 370 × 440 m, two or three storeys), one stream through the middle, a canal with straight edges and quays on its west side, one gate, and houses with gardens. The city keeps the wide river, the bending canals, the star-shaped moat, the long terraces and the office towers. Stores, stops and streets in the Centrum have moved; the designer: "The balance isn't really set yet, so if the locations change it's not a huge problem, just a thing to work on later." What moved is in PROGRESS.md, W1.1.

## Q68. A larger region round today's map?
Raised by the designer on 2026-12-22: show where the game can grow, "even if the current game version doesn't use it": a sea and a beach, villages, towns, two or three cities, malls, train tracks, maybe an airport, some terrain height. The present town stays as it is, and the game zooms in on the part where the action is. No new assets: "an area marked as 'planned to be x' is enough."
**Decided (2026-12-22):** a region of 48 × 32 km with three cities, six towns, fifteen villages, an airport, a container port, malls, greenhouses, factories, a railway, a polder below sea level and hills up to about 100 m, all marked as planned. The planning view opens on today's map ("Your area") and can zoom out to the whole region. The designer on the drawing: "I like it purely on a visual perspective."
The traffic, the routes, the day and the saves don't use any of it. Every name is a placeholder. Still open: what today's town is called (it has no name of its own; "Gemberdam", which the demo's city was called until it became Lindervoort, is a suggestion), and in what order the places open.

## Q69. Are the region's roads worth choosing between?
Raised by the designer on 2026-12-22: "the routes and the busyness on it really determine whether the game is fun or not ... it's just the gameplay factors that I'd want facts on."
Measured with a separate tool on the first drawing and on changed ones. The traffic followed the designer's plan: people drive from home to work, shops and back by the time of day, and most take their usual road. The stores, inhabitants and jobs were made up for it, so read the numbers as a comparison and not as a forecast.

| | First drawing | As planned now |
| --- | --- | --- |
| Stores with a real choice of road during the day | 13% | 49% |
| Stores whose second road takes at most 15% longer at 08:00 | 33% | 69% |
| Extra driving time at 08:00, on average and at most | 6 and 14 min | 7 and 20 min |
| An accident on the usual road: wait, or drive round | 15 and 4 min | 15 and 3 min |

What made the difference, together: four more provincial roads (Nieuwe Polderweg, Beekdalseweg, Waardkerkseweg, Zeedijkweg), seven narrow stretches of motorway where traffic jams first, five provincial roads with two lanes each way, and drivers who keep to their usual road. Without the two-lane roads the 49% is 36%. The new roads alone don't help (10%), and habit alone gives 23%.
Default: the region is drawn that way. It means that the traffic has to work per direction, from where people live and work, before the larger region can open; S1's traffic model doesn't do that yet.

## Q70. Can the player choose where the distribution centres stand?
Raised by the designer on 2026-12-22: "I am wondering whether the game is better if the player can decide on the location of the distribution centers themselves."
Measured with the same tool, as the cost per day compared with the best place:
- Staying at today's depot costs nothing extra with 10 stores spread evenly, about €50 a day with 20 or 30. When the chain grows towards one city it is €2, €193 and €271 a day with 10, 20 and 30 stores. So the place matters, and it matters more the more the player specialises.
- A second centre saves at most about €40 a day at 20 stores and €185 to €317 a day at 30, before rent. The GDD opens it at 6 to 10 stores, which is too early to pay for itself.
- Building anywhere at all is only about 5% better than choosing from 24 plots, so a short list of plots loses little and is easier to compare.
Proposal: yes, from about six plots with rents that differ by €50 to €200 a day, so that the best place isn't obvious. Plots A to F on the map are those that came out well. The first move, or a second centre, comes at 15 to 20 stores.
Default until the designer decides: the plots are only marked on the map; the depot stays where it is.

## Q71. Where do the goods go in?
Raised by the designer on 2026-12-22: "Most supermarkets have back doors or even entire unloading areas and only rarely the produce gets rolled in through the front. That might be something we should plan for."
Today a stop is only a node on the street, for the rules as well as for the picture, and the 3D store has one door, at the front.
Proposal: every store gets a delivery point of one of three kinds, that says where vans stop and where the goods go in:
- **Front door:** old-town stores with houses on both sides, such as the Centrum on its quay. The van stands in the street and the roll cages cross the pavement.
- **Back door:** stores in a neighbourhood or a village. The van drives round to a yard or an alley behind, which the map needs as a road of its own.
- **Loading area:** the big stores at the edge of town, with docks for trucks, as the GDD already says ("big supermarkets with car parks and loading docks").
It could matter for the game too, not only for the look: unloading at a dock is quicker per roll cage, a yard holds only so many vehicles at a time or only small ones, and a van at the front door is in the way of the street. That would be a contract change (a kind and a place per store on the map), so it's best done together with the first store that needs it.
**Decided for the picture (2026-12-22):** all three kinds are built, in step 3 of the tour (Q66; PROGRESS.md, W3.3): the Centrum and Lindervoort have a front door, Noordijk, Zeeduin, Gembermond and Hoge Dijk a back door, and the outlet centre a loading area with docks. The designer on the first layout: "If the large gray area behind the store is supposed to be the loading bay, I suggest making it a parking lot with a smaller loading bay area." So the van reverses into a small loading bay, and customers park beside it.
Default for the rules: they stay as they are until the designer decides whether the kinds should differ in the game.

## Q72. Which streets are one-way?
Raised by the designer on 2026-12-22: "Some streets, especially smaller city streets, will be one way."
The map and the rules have one-way streets since M0: routes keep to them, and the map check refuses a map in which a one-way street leaves a place that can't be reached or left. But only the two quays in the Centrum use it, 13 of the region's 354 pieces of road. The demo's city has none, and the planning view doesn't show the direction of a street.
Proposal:
- **Where:** in cities many of the narrow streets, mostly in pairs that run opposite ways; in towns some streets of the old centre; in villages none. Through roads stay two-way.
- **On screen:** arrows on the planning map once you are zoomed in, and signs at the ends of the street in 3D.
- **In the game:** a store in a one-way street is reached from one side only, so the order of stops matters more there. A van that delivers in a narrow one-way street holds up what is behind it (with Q71's front door).
Default: the streets that step 3 of the tour adds (Q66) got their directions by this rule, and so did the city of the demo. In today's town nothing changes until the balance is set, because it moves the routes to the Centrum.

## Q73. A maximum speed on every road
Raised by the designer on 2026-12-22: "Every road should have a maximum speed."
Every road has a speed already: its own (`speedLimit` in the map) or else its road type's (`roadTypes.json`: motorway 100, main road 50, city street 30, old town 20 km/h). In the rules that is the speed on an empty road and not a maximum: in a quiet quarter of an hour the trip variation makes a drive up to 3% faster on a motorway and up to 19% faster in the old town. The player can't see the speeds anywhere.
Proposal:
- The number becomes a real maximum: rush hour, incidents and the trip variation only make a drive slower. To keep today's travel times, the usual speed then lies a little under the maximum.
- The planning map shows the maximum of a road when you point at it, and the 3D world has the signs.
- Two choices for later: a lower maximum for trucks, and whether a daredevil may drive faster at the risk of a fine.
Default: whatever drives in the 3D world keeps to the maximum. The rules stay as they are until the designer decides, because every travel time depends on them.
