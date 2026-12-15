# Open questions

Design questions the GDD leaves open for the MVP. Each has the default the build brief uses until the designer decides; `BUILD_BRIEF.md` marks the places with **[Qn]**. When one is answered, write the answer under it, update the brief, and mark it **Decided**.

The first five change the most code if the default is wrong.

## Q1. Who decides how much each store gets?
The GDD has owners who order (the over-orderer "orders far too much and then blames you for the waste") and a player who plans "orders, vehicle loads and routes", within "strictly logistics".
**Default:** owners place an order per line per delivery day, from their own forecast and personality. The player decides when and how it arrives: which trip, split into drops, or brought forward a day when the backroom has room. Delivering less than ordered costs goodwill unless the cause was unforeseeable; delivering more isn't allowed.
**Status:** open.

## Q2. Where does the depot's stock come from in the MVP?
Suppliers and contracts are out of MVP scope, but the heatwave and marketing scenarios need stock to plan ahead with.
**Default:** the player orders depot stock per line; it arrives after a fixed lead time (ambient 2 days, chilled 1 day) at a fixed unit cost, with no supplier limits.
**Status:** open.

## Q3. What does the MVP score?
The GDD names bankruptcy as a failure state, but the board and money pressure aren't in the MVP list.
**Default:** no bank balance and no bankruptcy. Each day reports cost in euros (km, driver hours with overtime, vehicle day rates, spoilage, depot holding cost), service (slots, empty-shelf hours, lost sales, short deliveries) and relationships (goodwill, credibility, trust, fatigue).
**Status:** open.

## Q4. When does a driver find out about an accident?
**Default:** a veteran hears about it when it starts; other drivers when they reach the queue. Rookies plan on free-flow times, like a satnav that ignores the rush hour.
**Status:** open.

## Q5. Which parts of Staff are in the MVP?
The MVP list says "named drivers with driving-time limits and a simple fatigue meter". The reroute intervention needs drivers who know some roads and not others, and who can push back.
**Default:** in: the four archetypes, known roads, route notes, trust, fatigue. Driver suggestions ("Better if I do store Y before store X") only if S5 has time. Out: team leads, planners, vacancies, the career ladder, probation and policies.
**Status:** open.

## Q6. Can an owner leave the chain in the MVP?
**Default:** no. Low goodwill shows as warnings and messages only.
**Status:** open.

## Q7. What counts as "travel time" on the live label?
The GDD shows normal travel time and expected delay separately, "so players learn traffic patterns".
**Default:** as in the canvas prototype, travel time is the free-flow time and delay is everything above it, rush hour included, with the causes on hover. The alternative is to count the usual rush hour as normal and show only the unusual part as delay.
**Status:** open.

## Q8. How long is each scenario, and what are its goals?
**Default:** the day counts in the brief's scenario table (§7.3), and goals written per scenario as targets on service with a cost ceiling, for example "no empty drink shelves during the heatwave, under € X". The numbers are set in S3 once the bots have been run.
**Status:** open.

## Q9. The MVP region
**Default:** the canvas prototype's town (old town with canal and Centrum, the park, Oosterwijk, the ring road, the depot and mega mall to the south), widened with a motorway, a provincial road, one or two villages and an out-of-town store, to give up to six store sites and the motorway-against-shortcut choice. Store and village names beyond the canvas's are placeholders.
**Status:** open.

## Q10. A seventh scenario for the wear-out question
The GDD asks whether manual planning wears out at around six stores, but none of its six scenarios has six stores.
**Default:** add "Six stores": six stores, ambient and chilled, the full MVP fleet, an ordinary week.
**Status:** open.

## Q11. Does weather affect traffic in the MVP?
**Default:** no. Weather drives demand only (the heatwave). Snow and storms on the roads come after the MVP.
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
The MVP list has "a simple fatigue meter". The GDD's Staff section has tired drivers who are slower and make mistakes, from readable states, never pure dice.
**Default:** above a first threshold the driver unloads more slowly; above a second, errors (wrong drop, damaged goods) become possible. Below the second threshold the chance is zero, and the driver card shows the band.
**Status:** open.
