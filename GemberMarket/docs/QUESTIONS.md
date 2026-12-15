# Open questions

Design questions the GDD leaves open for the MVP. Each open one has the default the build brief uses until the designer decides; `BUILD_BRIEF.md` marks the places with **[Qn]**. When one is answered, write the answer under it, update the brief, and mark it **Decided**.

## Scope review, 2026-12-15
The designer moved three things from the MVP to the next phase: the whole region in 3D with the smooth street-to-map zoom, fatigue errors, and the hero assets other than the e-van, roll cage and store front. The council stays in the MVP. The brief's §12 lists everything that comes later. The designer welcomes challenges to MVP scope: propose moving something to a later phase here rather than building it.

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
**Default:** no. Low goodwill shows as warnings and messages only, and makes the owner less willing to grant a later slot.
**Status:** open.

## Q7. What counts as "travel time" on the live label?
The GDD shows normal travel time and expected delay separately, "so players learn traffic patterns".
**Default:** as in the canvas prototype, travel time is the free-flow time and delay is everything above it, rush hour included, with the causes on hover. The alternative is to count the usual rush hour as normal and show only the unusual part as delay.
**Status:** open.

## Q8. How long is each scenario, and what are its goals?
**Default:** the day counts in the brief's scenario table (§7.3). Goals are written per scenario as a balance target plus a service target, for example "end the heatwave week above € X with no empty drink shelves". The numbers are set in S3 once the bots have been run.
**Status:** open.

## Q9. The MVP region
**Default:** the canvas prototype's town (old town with canal and Centrum, the park, Oosterwijk, the ring road, the depot and mega mall to the south), widened with a motorway, a provincial road, one or two villages and an out-of-town store, to give up to six store sites and the motorway-against-shortcut choice. The Centrum neighbourhood is also the mood-test block and the MVP's only 3D area. Store and village names beyond the canvas's are placeholders.
**Status:** open.

## Q10. A seventh scenario for the wear-out question
The GDD asks whether manual planning wears out at around six stores, but none of its six scenarios has six stores.
**Default:** add "Six stores": six stores, ambient and chilled, the full MVP fleet, an ordinary week.
**Status:** open.

## Q11. Does weather affect traffic in the MVP?
**Default:** no. Weather drives demand only (the heatwave). Snow and storms on the roads come later.
**Status:** open.

## Q12. Return flows
Deposit bottles and empty roll cages are in the GDD but not in the MVP list.
**Default:** out of the MVP.
**Status:** open.

## Q13. Charging electric vans
**Default:** an electric trip longer than the range can't be planned, and a van charges at the depot between trips, at a rate in `balance.json`.
**Status:** open.

## Q14. Night deliveries
The city-centre owner "keeps asking for night deliveries", but quiet-delivery certification is a later technology.
**Default:** in the MVP the requests arrive as messages only; night deliveries can't be planned.
**Status:** open.

## Q15. Warehouse staff
The GDD has warehouse staff whose loading time shows on the timeline.
**Default:** not modelled in the MVP. Loading takes a fixed number of minutes per roll cage.
**Status:** open.

## Q16. Fatigue errors in the MVP
**Decided (2026-12-15).** Moved to the next phase. In the MVP fatigue is a meter that slows unloading above a threshold.

## Q17. Does the control room see an accident before the drivers do?
The answer to Q4 sets what drivers hear. The GDD has auto-pause on accidents and "ask the driver to reroute" as an intervention.
**Default:** yes. The player's map shows an incident the moment it starts, so telling a rookie about it before the hourly advisory is the reroute intervention's main use. The alternative is that the player also learns from the news radio, 0–15 minutes later.
**Status:** open.

## Q18. Should a missed slot cost money?
With a balance (Q3), money is the number players watch. A missed slot costs money only when the delivery is refused; an empty shelf costs the store sales but costs the chain only goodwill.
**Default:** no penalty in the MVP. Goodwill counts through scenario goals and owners' willingness to grant later slots. If bots or playtests show players ignoring empty shelves because they don't hurt the balance, add a penalty per missed slot, set per store in content (a service agreement).
**Status:** open; revisit after S3.
