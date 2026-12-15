<!--
Snapshot of the designer's Claude Doc "GemberMarket Logistics — Design Document"
(https://claude.ai/artifact/JLCtE3qD99SBQJwekUMzfR), taken 2026-12-15 at doc revision 47.
The Claude Doc is the master copy. Don't edit this file by hand: when the doc changes,
replace this snapshot with a fresh export and note the new revision here.
-->

# GemberMarket Logistics — Design Document

2026-12-14 · Gemberkoekje

## Pitch and pillars

You are the logistics manager of GemberMarket, a supermarket chain that grows from two small stores to a national network of super-hubs, hubs, distribution centres and stores. Your job is to keep every shelf stocked without overstocking: plan deliveries, run a fleet through believable traffic, and fix things when the plan meets reality.

The tone is a long Transport Tycoon-style campaign, played in pausable real time. Slow by design, with crises that have deadlines.

**Pillars**

1. **Plan, then adjust.** Planning is the core activity, but every plan meets traffic, weather and marketing. A warning is only meaningful if the player can still act on it.
2. **Every failure has a readable cause.** An empty shelf can always be traced back to why, in one or two clicks.
3. **From doing to designing.** Early on you route every van by hand. As the network grows you write policies and staff carry them out. In the end you manage people and exceptions, not vans.
4. **Strictly logistics.** You don't set prices or choose the range. Stores are franchise customers you can disappoint but not command.
5. **A world you want to watch.** Brightly coloured vans driving through living streets, not just lines on a map.

## Core loop

Each in-game day runs through four phases. The game runs in pausable real time with speed controls, but in practice it plays almost like a turn-based game.

1. **Plan:** stock levels and forecasts per store, orders, vehicle loads and routes on a timeline per vehicle.
2. **Watch:** vans drive through live traffic. Each van shows its departure time, expected travel time plus delay, and arrival time, next to the store's time slot.
3. **Adjust:** when an arrival time slips towards the end of a slot, the player pauses and intervenes (see Interventions).
4. **Review:** an end-of-day report shows what went wrong and why. Every missed slot, empty shelf or spoiled batch names its cause, and staff comment on the day, including on the player's own interventions.

Auto-pause can be set per event type (accident, an arrival time moving into orange or red, a refused council exception, an expiring franchise offer).

## Progression and scale

The game opens with a newspaper headline: GemberMarket is expanding to a second store. From there, scale grows along three axes: the number of stores, the product categories and the geographic area. Each new layer arrives when the previous way of working stops coping.

**Network tiers**

| Tier | Typical trigger | What it teaches |
|---|---|---|
| Stores supplied from a backroom with one van | Start (2 stores) | Basic stock, orders and routing |
| Local distribution centre | Around 6–10 stores | Consolidation, fixed routes, the first policies |
| Regional hub | Several distribution centres | Flows between layers, the bullwhip effect |
| Super-hub | National scale | Network design, managing only the exceptions |

**Product categories**, in unlock order, each adding a new kind of pressure:

1. **Ambient:** the basics.
2. **Chilled:** time pressure. Dairy has roughly a week of shelf life.
3. **Frozen:** money pressure. Long shelf life, but freezer vehicles and cold storage are expensive.
4. **Fresh produce:** both pressures at once, plus unpredictable supply.

**Expansion**

- Franchise owners approach the chain with offers. Each offer is a card with location, store size, the product categories they want, owner personality and sometimes a sweetener.
- Offers expire after a few weeks. The player accepts when they think they're ready, but can't wait for the perfect store.
- The board has limited patience. Turning down too many offers raises growth targets and triggers press headlines.
- Rarely, expansion is forced on the player, for example the board buying a rival's six stores in another province. This is a mid- and late-game shock, not the normal way to grow.

**Setting:** contemporary for the MVP. A historical mode, with decades unlocking technology, is a possible later extension (see Technical notes).

**Technology** comes as contracted services rather than a research tree: real sales data from the tills (the fix for the bullwhip effect), route-planning software, multi-temperature trailers, quiet night-delivery certification.

Between tier jumps, board targets, newspaper challenges and optional contracts give the mid-game structure.

## Stores and franchise owners

Stores are run by independent franchise owners who use the chain's name and supply network. They are customers, not subordinates: an owner who is unhappy for long enough leaves the chain.

**Store properties**

- **Location type:** city centre, suburb, village, out-of-town. Location sets access rules and traffic exposure.
- **Backroom capacity**, per temperature class. A city store has almost none and needs small, frequent deliveries. A large suburban store can take a full trailer twice a week.
- **Delivery slot**, for example 07:00–11:00 in a restricted centre.
- **Access restrictions:** maximum vehicle size, zero-emission zone, noise rules for night deliveries.
- **Receiving staff:** whether anyone is there to accept an early or night delivery.

**Owners as characters**, each with a personality that shapes how they react. Examples:

- The complainer who escalates every late delivery.
- The over-orderer who orders far too much and then blames you for the waste.
- The city-centre shop owner who keeps asking for night deliveries.

**Goodwill and credibility.** Each owner tracks goodwill (how satisfied they are) and the chain's credibility with them (how much they believe your explanations). Both drop with failures. Credibility also drops every time you claim force majeure.

## Goods, cold chain and suppliers

Temperature class decides how goods are transported and stored. Shelf life decides how hard a mistake hurts.

| Class | Example | Shelf life | Main pressure |
|---|---|---|---|
| Ambient | Cola, toilet paper | Months | Space and money tied up in stock |
| Chilled | Yoghurt, milk | About a week | Time |
| Frozen | Frozen pizza | Months | Expensive equipment |
| Fresh produce | Strawberries | Days | Time and supply |

**Transport.** Vehicles carry one temperature class, unless they are multi-temperature trailers with movable walls. How to split a trailer between classes is a loading puzzle.

**Unit of load:** roll cages for stores, pallets between distribution centres and hubs.

**Suppliers.** All brands are fictional (an off-brand cola, never the real one).

- **A-brands:** customers ask for them, they cost more, and the supplier sets the terms.
- **Private label (the chain's own C-brand):** contracted with a factory. Cheap, but with minimum order quantities and long lead times. You commit to 40,000 litres of cola and only then find out whether summer turns up.

**Demand drivers:** weather (heatwave drinks and ice cream), holidays (Sinterklaas, Christmas), paydays, and marketing promotions the logistics team didn't plan.

**Return flows:** deposit bottles and cans, empty roll cages and crates. A truck that drives back empty is wasted money.

**Waste:** spoiled goods cost money and goodwill. Donating near-dated stock to a food bank is a possible mitigation.

## Fleet

The fleet ranges from small electric vans that can enter restricted city centres to large trailers that only fit at suburban and out-of-town stores.

**Vehicle properties:** capacity in roll cages, temperature class (or multi-temperature), size class (which access rules it passes), power (diesel or electric, with range limits for electric), noise rating (quiet night-delivery certified or not).

**Lease vs. buy** is a core strategic decision:

- **Lease:** higher monthly cost, but vehicles can be returned when the network shrinks.
- **Buy:** cheaper while growing. When stores leave the chain, bought vehicles can only be sold for a fraction of their purchase price.

**Spare capacity.** A spare van in the depot costs money every day it sits idle, but it is the strongest fix in a crisis. How much slack to keep is a deliberate choice.

**Hauling for others.** Idle vehicles can take third-party haulage contracts. Less profitable and a distraction, but a way to cover fixed costs during a slump. It also creates a dilemma when your own network suddenly needs a truck that is out on someone else's job.

## Staff

Staff works the same way as the fleet. Spare people cost wages every day, even when there is nothing to run. Too few people means overtime and early starts, until they ask for raises, call in sick or quit.

**Roles**

- **Drivers:** run the routes.
- **Warehouse staff:** pick and load roll cages at distribution centres and hubs. Loading takes time, which shows on the vehicle timeline.
- **Planners (later in the game):** carry out the player's policies for a depot or hub. See Policies run through people.

**Named drivers.** Every driver is an individual with a name, a history and a personality. A rookie hired in the first week can grow into a veteran who knows every trick of the trade, and the player's bond with them is part of the game.

**Drivers choose the roads.** The player sets the order of stops. Each driver picks the roads based on experience and personality, expressed as weights on expected travel time and its spread:

- **Cautious:** avoids uncertainty and prefers the motorway, even when it is longer.
- **Daredevil:** looks only at expected travel time and gambles on the shortcut through town.
- **Rookie:** knows only the main roads and follows the satnav into rush hour.
- **Veteran:** knows extra roads and estimates better when jams will start.

Experience literally means a bigger map in the driver's head and better traffic estimates.

**Visible before departure.** The planner shows each driver's intended route with a note, for example "Kevin: via the ring road, about 35 min". Commenting before departure is cheaper than steering mid-route. During the trip the overlay shows the driver's reasoning, for example "Tom: skipping the ring road, there's a jam".

**Drivers can propose changes.** A driver can message a suggestion, for example: "Big trouble on the motorway today. Better if I do store Y before store X and take the city streets." The player accepts or declines. Veterans suggest more often and more usefully; rookies rarely do.

**Trust runs both ways.**

- Rookies welcome guidance. Veterans dislike being overruled, especially when they turn out to be right.
- Accepting a good suggestion builds trust. Declining one that would have worked costs it.
- Letting a veteran do things their way and watching them arrive on time is where the bond comes from.

**Bond moments:** pairing a rookie with a veteran for training, a competitor trying to poach a driver, a retirement with a farewell in the newspaper.

**Policies run through people.** There is no abstract automation layer. The player writes simple, stable policies ("store Y gets a daily chilled delivery", "reorder cola below 20 cases", "chilled goods go on the early run") and staff carry them out. The rules barely change; the people executing them do.

- Execution quality depends on skill, experience, fatigue and personality.
- That produces human errors for the player to solve: a planner who ordered for a normal week and missed the heatwave forecast, a dispatcher who forgot a delivery slot, a picker who loaded the wrong roll cage.
- Errors must come from readable states (fatigue, inexperience, too many people to oversee), never from pure dice, so the player can see them coming and prevent them.
- The fix is a people decision: coach, reassign, hire, add slack, or tighten a policy.

**Career ladder.** Roles are filled through vacancies (see Filling a role), and each step changes how someone contributes.

| Role | What they do | What their experience adds |
|---|---|---|
| Driver | Runs routes | Their own route knowledge |
| Team lead / dispatcher | On the radio, guiding a group of drivers | Shares their route knowledge with the team; rookies under them perform better and learn faster |
| Planner | Runs planning and policies for a depot or hub | Better forecasts, fewer ordering mistakes |

Promotion is a trade-off:

- Promoting your best driver takes them off the road.
- Being a great driver doesn't make someone a great dispatcher. Route knowledge and communication are separate skills.
- Some staff don't want promotion, or want a raise to take it.

**Stepping back.** A promoted employee can return to their old role in two ways:

| Path | Morale | Pay |
|---|---|---|
| They ask to step back, because they don't enjoy the new role, and the player agrees | No penalty | They keep their higher pay, unless the player cuts it, which costs morale |
| They ask to step back and the player refuses | Keeps dropping while they stay in the role | Unchanged |
| The player demotes them | Drops | A pay cut on top drops morale further |

**Probation period.** Every new role starts with a probation period of a few weeks, during which either side can end it easily.

- An internal employee who steps back during probation, or is moved back by the player, returns to their old role and old pay without a morale penalty.
- An external hire who doesn't work out during probation simply leaves the company.
- After probation, the stepping-back rules above apply in full.

**Filling a role.** Promotion is never a button. When the player needs, for example, a team lead, they post a vacancy. Typically one internal colleague applies (Tom) along with two outside candidates. Applications show clues in the candidate's own words, never a stat sheet.

| Candidate | Brings | Lacks | Risk |
|---|---|---|---|
| Internal, such as Tom | Knows the company, the routes and the team; colleagues trust him | No experience in the new role | A great driver may be a poor lead; his spot on the road needs filling |
| External, from a rival | Experience in the role | Doesn't know your company, routes or people | May not gel with the team's personalities |
| External, from outside logistics | Management experience | No driving or route knowledge | Can run the radio, but can't teach rookies the back roads |

Example clues: "The rookies already come to me when they're stuck" suggests lead potential. "I'd mostly keep driving, just with a radio" suggests not. "At my last company we did everything by the book" may clash with a team of improvisers.

**Experience per role.** Each employee has separate experience for every role (driving, team leading, planning, warehouse work), plus knowledge of this company (routes, stores, colleagues). Abilities combine: a team lead's coaching depends on both team-lead experience and driving experience. Tom starts as a strong driver and a novice lead; an external lead may be the reverse.

**Team fit.** Personalities interact. A by-the-book lead over improvising veterans causes friction, which costs team morale and the lead's authority. A good fit makes a team better than the sum of its people.

This ladder matches the network tiers: the bigger the network, the more the player manages people who manage people.

**Chain of command.** The player can always intervene directly, in two ways:

| Route | Effect | Cost |
|---|---|---|
| Through the team lead ("Tom, get your rookies off the ring road") | Slower, and depends on the team lead's communication skill | Little, unless the player overrules the team lead often |
| Past the team lead, straight to the rookies | Immediate and exact | The team lead's authority drops, so their team listens to them less afterwards; the rookies get stressed |

The team lead's authority works like the credibility used for force majeure. A one-off bypass in a real crisis, or while the team lead is overloaded, is forgiven. Making a habit of it isn't, and slowly turns the player back into a micromanager whose team leads no longer lead.

**Staff reactions in the end-of-day report.** The game knows whether each bypass was justified: had the team lead missed the problem, or were they about to act? The team lead's reaction in the report says so, in their own voice:

- Justified: "Thanks boss, I overlooked where that driver was going and you made sure he got there on time."
- Unjustified: "I was about to radio him when you turned up. You're the boss, but frankly, I don't appreciate it when you do that."

Personality colours the tone: a gruff veteran says it bluntly, a new team lead might only hint at it. These lines are how the hidden numbers (trust, authority, morale) become readable. Drivers react the same way to accepted or declined suggestions and to being overruled.

**Driving-time rules**, modelled on EU rules: at most 9 hours of driving a day, and a 45-minute break after 4.5 hours. The planner includes required breaks in a route, and a route that breaks the rules cannot be scheduled.

**Fatigue and morale**

- Overtime, early starts, night shifts and last-minute changes raise fatigue.
- Tired drivers are slower and make more mistakes: the wrong drop, damaged goods.
- Low morale leads to pay-rise demands, sick days and resignations with a notice period.

**Hiring options**

| Option | Upside | Downside |
|---|---|---|
| Permanent staff | Cheaper per hour, gain experience | Paid even when idle |
| Agency temps | Flexible, hired at short notice | More expensive, slower because they don't know the routes or stores |
| Overtime | No hiring needed | Fatigue and morale |

**Experience.** Drivers who run the same route get faster and learn each store's quirks. Stable routes pay off, and reshuffling every day costs efficiency.

**Labour market.** Busy periods such as December make hiring hard and temps expensive. Possible events: a pay demand, a wave of flu, a strike threat in the late game.

As elsewhere, every staffing problem records its cause, for example "driver fatigued after three early shifts in a row".

## Traffic model

Traffic should feel believable through patterns the player can learn, with uncertainty they can plan around. It does not need individual-car simulation for routing; the cars on screen are visual (see Visual direction).

**Per road segment:**

- **Base speed by road type:** motorway, main road, city street, old town.
- **Congestion curve by time of day, per road type.** For example, the ring road jams at 07:30–09:00 and 16:30–18:30, city streets are busy all day, motorways are empty at night.
- **Variation:** a random spread on every trip, always within the pattern.

**Events as modifiers:**

- **Accidents:** sudden, unforeseeable.
- **Roadworks:** announced weeks ahead.
- **Local events:** football match, market day.
- **Weather:** snow, storms.

**Trade-offs it creates:**

- **Driving at night or early** avoids jams, but needs receiving staff and quiet-delivery certification.
- **Route choice:** the motorway is longer but reliable, the shortcut through town is faster on paper but more variable.
- **Grouping stops:** the store behind the jam goes on the early run.

**Seeded randomness.** Scenarios use a seed so the same week can be replayed to test whether a different plan would have worked.

**Every delay records its cause** (rush hour, accident, roadworks, late departure). The review screen, the force majeure mechanic and the franchise owners all read from this.

**Phasing.** The MVP on a fixed map uses the hand-tuned congestion curves above. The flow model below replaces them once maps are generated and events matter. Traffic sits behind an interface, so the rest of the simulation does not notice the switch.

**Flow model: emergent congestion without individual cars.** Traffic is simulated as flows between zones, so bottlenecks still emerge from sources, destinations and times.

1. **Demand.** The map is split into zones (residential areas, business parks, the old town, schools, the mega mall, stores, the stadium). Each zone type has a demand profile over the day. Together they produce an origin-destination matrix per time block of about 15 game minutes.
2. **Route choice.** Each flow is assigned to the fastest route using the previous block's travel times. When a road jams, the next block shifts traffic to alternatives, so rerouting and knock-on effects emerge without scripted rules.
3. **Flow propagation (cell transmission model).** Roads are cut into short cells with a capacity and a maximum density. Traffic only moves into a cell as far as that cell can take it. A lane drop is a cell with lower capacity; queues grow backwards and can spill back into junctions upstream.

Events change these layers: an accident cuts the capacity of a few cells, roadworks close cells for a known period, a football match adds a demand spike to the stadium zone, rain lowers capacity everywhere, school holidays remove commuting demand. The player's vans and competitors' trucks count as flow. Delays can name their real cause, such as "morning commute from Westwijk to the business park plus the lane drop at the bridge".

**The camera never changes the outcome.** The macro model is the only truth. The cars on screen are a decorative micro layer:

- Cars are spawned to match each segment's density, inflow and bottleneck capacity from the macro model.
- They use a real car-following model with zipper merging, so lane drops show stop-and-go waves and messy merging, while average throughput matches the macro numbers.
- The watched van drives as a micro car (braking, waiting, squeezing into gaps), but its time at the end of each segment is fixed by the macro model. Small invisible corrections keep it on that schedule.
- Later option: a micro bubble around each of the player's own vans that is always simulated, watched or not, for local events such as getting stuck behind a delivery truck. Only if decorative traffic feels fake in playtests, and calibrated against the macro model.

**Calibration.** During development, the micro model is run offline for each road type (lane drop, signalised junction, roundabout, old-town street) at different densities. The results become the capacity and speed tables the macro model uses, so both layers agree by construction.

**Random numbers.** Simulation randomness is counter-based: the variation for segment X in time block T is a hash of (world seed, X, T), whoever asks and in whatever order. Rendering uses its own separate random source, so watching can never shift a later outcome.

## Planning interface and live overlay

Planning is schedule-first: a timeline per vehicle showing stops, loading time and each store's delivery slot. The map supports the timeline.

**Trips have a fuzzy end.** Each trip on the timeline shows a typical and a worst-case duration ("usually 35 min, worst case 60"). How much buffer to leave is a decision: plan tightly and squeeze in an extra stop, or plan safely and drive half-empty.

**Live van overlay**, in the style of a navigation app:

> Left 07:52 · travel time 24 min + 9 min delay · arrival 08:25 · slot closes 11:00

- Normal travel time and expected delay are shown separately, so players learn traffic patterns without tutorial text.
- The arrival time updates live. The label is green while there is room, orange when the margin gets thin, red once the arrival time is past the end of the slot.
- The jump from orange to red is the natural moment to pause.

**Scaling the overlay.** With a few vans every van gets a full label. As the fleet grows, vans that are on schedule collapse to small dots and only at-risk vans keep a label, as in a real logistics control room.

**Traffic layer.** When zoomed out, roads are coloured by congestion. When zoomed in, the actual traffic is visible (see Visual direction).

## Interventions and force majeure

The player can intervene during a route. Without this, a red label is just a failure state and an orange one is meaningless.

**Interventions, from cheap to expensive**

| Intervention | Cost | Limit |
|---|---|---|
| Ask the driver to reroute | Driver trust, depending on the driver and how often you overrule them | Only roads the driver knows; a veteran may push back |
| Swap the order of stops | Free | Can push the problem to another store |
| Skip a stop | Goodwill with that store | The store waits until the next delivery |
| Ask the owner for a later slot | Goodwill, or credibility if claiming force majeure | Depends on owner personality |
| Ask the council for a one-time exception | Time; the answer may come too late or be no | A limited number per period |
| Send a spare van from the depot | Only possible if spare capacity is kept | Fleet size |

**Force majeure.** The game knows the cause of every delay, and owners and the council judge it:

- **Unforeseeable** (an accident, a sudden closure): a force majeure claim is accepted and the council is open to an exception.
- **Foreseeable** (rush hour, roadworks announced weeks ago): the claim is rejected. "That road has been closed for a fortnight."
- **Track record counts.** The first claim of the month is accepted. The third gets a raised eyebrow, even if it really wasn't your fault.

Credibility is a resource the player spends, per owner and with the council.

Once team leads exist, interventions can go through them or past them. See Chain of command under Staff.

## Failure and recovery

The main failure spiral: unhappy stores leave the chain, the fleet bought for them sits idle, used vehicles sell for a fraction of their price, and the losses make it harder to serve the remaining stores.

**Failure states**

- Bankruptcy.
- Being fired by the board after missed targets.
- Stores leaving the chain until the network collapses.

**Making the spiral fair rather than hopeless**

- **Early warning:** goodwill trends per owner are visible, and the newspaper reports trouble ("Empty shelves at GemberMarket Schiedam for the third week running").
- **Risk is chosen:** lease vs. buy decides how badly shrinking hurts.
- **Ways back:** third-party haulage contracts, returning leased vehicles, selling vehicles.

**The newspaper** is a recurring interface: expansion announcements, failure headlines, the board's patience, and the business pages.

## Visual direction

The game should look like a living world, not an abstract map. You can follow your brightly coloured van, loaded with toilet paper and off-brand cola, through real-looking streets to a brightly coloured store.

**One world, two zoom levels**

- **Zoomed in: a stylised, colourful diorama.** Moving traffic, cyclists, pedestrians, vans braking at junctions. Readable and slightly toy-like rather than photorealistic.
- **Zoomed out: the planning view.** The same world turns into a clean map with congestion-coloured roads and van labels.
- **The transition between them is smooth.** The planning tool and the game world are the same place seen from different heights.

**The default European theme: a**** recognisably Dutch built environment**

- City centre: stores between other shops, with homes above them. Narrow streets and canals, cyclists everywhere.
- Suburb: a corner shop surrounded by brick terraced houses.
- Edge of town: big supermarkets with car parks and loading docks, distribution centres on business parks.

**Vehicles and stores**

- Vans and trucks in bright chain livery, easy to spot in traffic.
- A follow camera to ride along with a single van.
- Deliveries are visible: rear doors open, roll cages wheeled into the store.
- Delays are visible: the van slows, queues, brakes. The live label floats above it in both zoom levels.

**For the MVP**, visuals don't need to be final, but the look changes how the game feels. One street block at target quality (a store, its neighbours, live traffic, a van making a delivery) is worth building early as a mood test. Modular building pieces keep the city affordable to fill.

**Asset pipeline.** No generative AI image or 3D models for art: they are trained largely on scraped artwork without the artists' consent, and their output competes directly with those artists.

- **Buildings and street furniture:** procedural, assembled from modular parts (gable types, window rows, shop fronts, roof shapes). The art direction sets the parts and rules; code assembles them.
- **Hero assets** (vans, trucks, roll cages, the depot, GemberMarket stores): modelled in code through Blender's command-line interface.
- **CC0 libraries** (such as Kenney's kits) are allowed as placeholders.
- **The miniature look comes mainly from rendering,** not asset detail: a low sun, soft shadows, ambient occlusion, bevelled edges and a real depth-of-field tilt-shift.

## World and map

The world is a fictional region, procedurally generated in the full game. The MVP uses one fixed, pre-built level.

**Every generated region guarantees a mix:** several city centres, suburbs, villages with small stores, the odd mega mall in the middle of nowhere, and business parks with sites for distribution centres. Every store site must be reachable by at least one vehicle class.

**Themes.** The player picks a theme when starting a campaign. A theme changes which problem dominates, not just how the world looks.

| Theme | Layout | Dominant puzzle |
|---|---|---|
| European (default) | Compact historic centres, narrow streets, many villages close together, restricted zones and delivery slots | Access and timing |
| American | Grid towns, wide roads, big-box stores, large empty stretches between towns | Distance: travel time, electric range, driver hours |

More themes can be added as data: road styles, building sets, store size mix, distances and access rules per theme.

## MVP scope and scenarios

The MVP tests whether planning is fun. Growth and the satisfaction of numbers going up come later; they are mostly a matter of balancing.

**In scope:** one fixed, pre-built region with a city that has a restricted centre; 3–6 fixed stores; ambient and chilled goods; vans plus one truck type; named drivers with driving-time limits and a simple fatigue meter; the traffic model; the planning timeline; the live overlay; interventions; the end-of-day review.

**Out of scope:** expansion and franchise offers, frozen and fresh goods, distribution centres and higher tiers, suppliers and contracts, the board.

**Hand-made scenarios**, each isolating one mechanic. They will later double as the tutorial.

| Scenario | Setup | Tests |
|---|---|---|
| Baseline | Two stores, ambient only, one van | The basic loop |
| The city store | Slot 07:00–11:00, electric vans only, tiny backroom | Timing, access rules, small frequent deliveries |
| Heatwave week | Forecast on Monday, drink demand triples from Thursday | Planning ahead on a warning |
| Chilled goods | Dairy enters the range | Shelf life vs. full trucks |
| Marketing strikes | An unplanned buy-one-get-one-free deal starts next Tuesday | Reacting to a demand spike from inside the company |
| Accident | A seeded accident blocks the main route mid-morning | Interventions and force majeure |

**What the MVP must answer**

1. Does every plan involve a real trade-off?
2. Can the player trace every failure to its cause in one or two clicks?
3. Does manual planning start to wear the player out at around 6 stores? That is the intended hook for the policy layer. If it is tedious at 2 stores, the core needs work.

## Technical notes

- **Data-driven content.** Vehicles, product categories, regulations, upgrades and store types live in data files. Each entry has optional "available from / until" fields, which are unused in the MVP. A historical mode later becomes a content job, not a rewrite.
- **Simulation separate from presentation.** Routing, travel times, stock and demand run in a deterministic simulation. The diorama traffic is a visual layer driven by the simulation's congestion values, not the other way round.
- **Seeded randomness** for demand, traffic variation and events, so scenarios can be replayed exactly.
- **Every event carries a cause.** Delays, stockouts and spoilage store a structured cause (type, location, time, whether it was foreseeable). The review screen, the newspaper, force majeure and owner reactions all read from it.
- **Travel time is calculated per departure time,** from the road graph, the congestion curves and active events. The planner's typical and worst-case durations come from the same model.

**Engine: Godot (MIT-licensed).** Godot handles rendering, UI, input, audio and platform builds. The simulation stays an engine-independent library, so the presentation layer can be replaced. Switch away from Godot only if the project ends up fighting the engine more than using it; the most likely pressure point is rendering thousands of dynamic objects through Godot's node system.

**Simulation core: C#,** as a plain .NET library that Godot loads and that also runs headless for tests, balancing and replays.

- **Data-oriented in the hot paths:** flat arrays of structs, preallocated buffers, no per-tick allocations, so the garbage collector never causes hitches.
- **Bulk data across the Godot boundary:** one buffer per frame (for example vehicle transforms for instanced rendering), never one call per object.
- **Traffic behind an interface:** the rest of the simulation only asks how long a road segment takes at a given time. The per-segment congestion model answers now; an agent-based model can replace it later, possibly only around the camera.
- **Escape hatch:** if one hot loop (such as agent traffic) outgrows C#, move that loop into a native Rust library called from C#, rather than changing the whole core.

## Open questions

- Strictly logistics: final, or could stores' prices and markdowns come into play later?
- Policy layer: which policy types exist, and how do a staff member's skill, experience and fatigue translate into error rates?
- Map generation: which parameters define a theme, and how hand-made are its building sets?
- How does the board's patience and its growth targets work in numbers?
