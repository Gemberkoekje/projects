using GemberMarket.Core.Causes;
using GemberMarket.Core.Events;
using GemberMarket.Core.Goods;
using GemberMarket.Core.Routing;
using GemberMarket.Core.Staff;
using GemberMarket.Core.Text;
using GemberMarket.Core.Traffic;

namespace GemberMarket.Core.Game;

/// <summary>Trips on the clock (BUILD_BRIEF §5.2, §6.4, §6.7, §6.8): load, drive segment by segment, unload, come back.</summary>
public sealed partial class GameSession
{
    // At the planned loading time: load if the vehicle and the driver are at the depot; otherwise wait for them.
    private void TryLoad(Trip trip)
    {
        if (trip.Vehicle.BusyTrip >= 0 || trip.Driver.BusyTrip >= 0)
        {
            trip.Status = TripStatus.WaitingToLoad;
            return;
        }

        trip.Status = TripStatus.Loading;
        trip.LoadStart = Now;
        trip.Vehicle.BusyTrip = trip.Index;
        trip.Driver.BusyTrip = trip.Index;
        if (trip.Driver.ShiftStart < 0)
        {
            trip.Driver.ShiftStart = Now;
        }

        if (trip.Vehicle.Type.RangeKm > 0)
        {
            var charged = (Now - trip.Vehicle.BackSince) / 3600.0 * Numbers.Operations.ChargeKmPerHour;
            trip.Vehicle.ChargeKm = Math.Min(trip.Vehicle.Type.RangeKm, trip.Vehicle.ChargeKm + charged);
        }

        var loaded = 0;
        foreach (var stop in trip.Stops)
        {
            stop.Cargo = lines.Select(_ => new List<Batch>()).ToArray();
            foreach (var load in stop.Loads)
            {
                var taken = Take(depot[load.Line], load.Cases, stop.Cargo[load.Line], BatchKind.Depot);
                loaded += taken;
                if (taken < load.Cases)
                {
                    var storeLine = stop.Store.Lines[load.Line];
                    var cause = AddCause(CauseKind.DepotStockout, "", true, c => c with
                    {
                        Store = stop.Store.Entry.Id,
                        Line = lines[load.Line].Id,
                        Trip = trip.Id,
                        Cases = load.Cases - taken,
                    });
                    if (storeLine.DepotShortCause < 0)
                    {
                        storeLine.DepotShortCause = cause;
                    }
                }
            }
        }

        var seconds = LoadSeconds(trip);
        Log(EventKind.TripLoaded, e => e with
        {
            Trip = trip.Id,
            Vehicle = trip.Vehicle.Entry.Id,
            Driver = trip.Driver.Entry.Id,
            Cases = loaded,
            Seconds = seconds,
        });
        Schedule(Now + seconds, HappeningKind.TripDepart, trip.Index);
    }

    private void Depart(Trip trip)
    {
        var late = Now - trip.Depart;
        if (late >= Numbers.Operations.MinDelayCauseSeconds && late > 0)
        {
            trip.Ledger.Add(AddCause(CauseKind.LateDeparture, "", true, c => c with
            {
                Trip = trip.Id,
                Vehicle = trip.Vehicle.Entry.Id,
                Driver = trip.Driver.Entry.Id,
                Seconds = late,
            }));
        }

        trip.Departed = Now;
        trip.StopIndex = 0;
        Log(EventKind.TripDeparted, e => e with
        {
            Trip = trip.Id,
            Vehicle = trip.Vehicle.Entry.Id,
            Driver = trip.Driver.Entry.Id,
            Seconds = Math.Max(0, late),
        });
        BeginLeg(trip);
    }

    // Sets off to the next stop, or to the depot after the last one.
    private void BeginLeg(Trip trip)
    {
        var toStop = trip.StopIndex < trip.Stops.Count;
        var to = toStop ? trip.Stops[trip.StopIndex].Store.Node : depotNode;
        var place = toStop ? trip.Stops[trip.StopIndex].Store.Name : depotName;
        var from = trip.Drives.Count == 0 ? depotNode : trip.Drives[^1].Node;
        var profile = DriverProfile.Create(Content.Map, Content.Traffic, trip.Driver.Entry, trip.Vehicle.Class, trip.Driver.Knowledge);
        var drive = simulator.Begin(profile, from, to, Now, place, listen: false);
        trip.Drives.Add(drive);
        trip.Status = TripStatus.Driving;
        LogDrive(trip, drive, 0);
        if (drive.Status == DriveStatus.Stuck)
        {
            Stuck(trip);
        }
        else
        {
            StepDrive(trip);
        }
    }

    // At a junction: a break if the driving-time rules call for one, else the next segment, or the arrival.
    private void StepDrive(Trip trip)
    {
        var drive = trip.Drives[^1];
        if (drive.Status != DriveStatus.Driving)
        {
            return;
        }

        trip.Status = TripStatus.Driving;
        var driver = trip.Driver;
        var breakSeconds = Numbers.Staff.BreakMinutes * 60;
        if (drive.Node != drive.To && driver.SinceBreak >= Numbers.Staff.BreakAfterHours * 3600)
        {
            var cause = AddCause(CauseKind.DriverBreak, "", true, c => c with
            {
                Trip = trip.Id,
                Vehicle = trip.Vehicle.Entry.Id,
                Driver = driver.Entry.Id,
                Seconds = breakSeconds,
            });
            trip.Ledger.Add(cause);
            driver.SinceBreak = 0;
            drive.Time = Now + breakSeconds;
            trip.Status = TripStatus.Break;
            Log(EventKind.BreakTaken, e => e with { Trip = trip.Id, Driver = driver.Entry.Id, Seconds = breakSeconds, Cause = cause });
            Schedule(drive.Time, HappeningKind.TripStep, trip.Index);
            return;
        }

        var eventsBefore = drive.Events.Count;
        var legsBefore = drive.Legs.Count;
        simulator.Step(drive);
        LogDrive(trip, drive, eventsBefore);
        if (drive.Legs.Count > legsBefore)
        {
            var leg = drive.Legs[^1];
            driver.DrivingToday += leg.Exit - leg.Enter;
            driver.SinceBreak += leg.Exit - leg.Enter;
            trip.Metres += Content.Map.SegmentLength(leg.Segment);
        }

        switch (drive.Status)
        {
            case DriveStatus.Driving:
                Schedule(drive.Time, HappeningKind.TripStep, trip.Index);
                break;
            case DriveStatus.Arrived when trip.StopIndex < trip.Stops.Count:
                ArriveAtStop(trip);
                break;
            case DriveStatus.Arrived:
                ComeBack(trip);
                break;
            default:
                Stuck(trip);
                break;
        }
    }

    // The drive's notes and call-ins since an index, as the session's events.
    private void LogDrive(Trip trip, DriveProgress drive, int from)
    {
        for (var i = from; i < drive.Events.Count; i++)
        {
            var driveEvent = drive.Events[i];
            var kind = driveEvent.Kind switch
            {
                DriveEventKind.Departed => EventKind.RouteChosen,
                DriveEventKind.Rerouted => EventKind.Rerouted,
                DriveEventKind.SawQueue => EventKind.DriverCalledIn,
                DriveEventKind.Stuck => EventKind.DriverStuck,
                _ => EventKind.None,
            };
            if (kind == EventKind.None)
            {
                continue;
            }

            Log(EventKind.None, e => e with
            {
                Kind = kind,
                Trip = trip.Id,
                Vehicle = trip.Vehicle.Entry.Id,
                Driver = trip.Driver.Entry.Id,
                Segment = driveEvent.Segment,
                Incident = driveEvent.IncidentId,
                Text = driveEvent.Text,
            });
            if (kind == EventKind.DriverCalledIn && driveEvent.IncidentId.Length > 0)
            {
                Report(Array.FindIndex(incidents, x => x.Id == driveEvent.IncidentId));
            }
        }
    }

    // A bulletin goes out: drivers on the road who listen to the station hear it; the control room listens to the news.
    private void Air(RadioStation station)
    {
        var bulletin = radio.Bulletin(Now, station);
        if (bulletin.Items.Count == 0)
        {
            return;
        }

        if (station == RadioStation.News)
        {
            Log(EventKind.BroadcastAired, e => e with { Text = bulletin.Text });
        }

        foreach (var driver in drivers)
        {
            if (driver.BusyTrip < 0 || driver.Entry.Radio != station
                || trips[driver.BusyTrip].Status is not (TripStatus.Driving or TripStatus.Break or TripStatus.WaitingForSlot))
            {
                continue;
            }

            if (radio.Hear(bulletin, driver.Knowledge))
            {
                Log(EventKind.DriverHeard, e => e with { Trip = trips[driver.BusyTrip].Id, Driver = driver.Entry.Id, Text = bulletin.Text });
            }
        }

        if (station == RadioStation.News)
        {
            radio.Hear(bulletin, controlRoom);
            foreach (var item in bulletin.Items)
            {
                if (item.Kind is (RadioItemKind.Started or RadioItemKind.Active) && item.Incident >= 0)
                {
                    Report(item.Incident);
                }
            }
        }
    }

    // The control room learns of an incident, from the radio or a driver, whichever comes first (§6.4).
    private void Report(int incident)
    {
        if (incident < 0 || reported[incident])
        {
            return;
        }

        reported[incident] = true;
        controlRoom.Learn(incident, IncidentAwareness.Active);
        Log(EventKind.IncidentReported, e => e with { Incident = incidents[incident].Id, Text = incidents[incident].Road });
    }

    private void ArriveAtStop(Trip trip)
    {
        var stop = trip.Stops[trip.StopIndex];
        stop.Arrival = Now;
        AddLegCauses(trip);
        Log(EventKind.StopArrived, e => e with
        {
            Trip = trip.Id,
            Vehicle = trip.Vehicle.Entry.Id,
            Driver = trip.Driver.Entry.Id,
            Store = stop.Store.Entry.Id,
            Seconds = Now - stop.PlannedArrival,
        });
        var timeOfDay = GameTime.TimeOfDay(Now);
        if (!TryNextSlot(stop.Store, timeOfDay, out var slot))
        {
            MissSlot(trip, stop);
            NextLeg(trip);
        }
        else if (slot.Start.Seconds > timeOfDay)
        {
            var wait = slot.Start.Seconds - timeOfDay;
            if (wait >= Numbers.Staff.BreakMinutes * 60)
            {
                trip.Driver.SinceBreak = 0;
            }

            trip.Status = TripStatus.WaitingForSlot;
            Log(EventKind.WaitedForSlot, e => e with { Trip = trip.Id, Store = stop.Store.Entry.Id, Seconds = wait });
            Schedule(GameTime.At(Day, slot.Start), HappeningKind.TripUnload, trip.Index);
        }
        else
        {
            StartUnloading(trip);
        }
    }

    // Past the store's last slot: refused, and the goods ride back to the depot (§6.6, §6.12).
    private void MissSlot(Trip trip, TripStop stop)
    {
        var store = stop.Store;
        var lastEnd = store.Entry.Slots.Max(s => s.End.Seconds);
        var late = Math.Max(0, GameTime.TimeOfDay(Now) - lastEnd);
        var parents = new List<int>(trip.Ledger);
        if (stop.PlannedAfterSlot)
        {
            parents.Add(AddCause(CauseKind.NotPlanned, GameTextKeys.AfterSlot, true, c => c with
            {
                Store = store.Entry.Id,
                Trip = trip.Id,
                Vehicle = trip.Vehicle.Entry.Id,
                Seconds = stop.PlannedArrival,
            }));
        }

        var unforeseeable = parents.Where(p => !causes[p].Foreseeable).Sum(p => causes[p].Seconds);
        var foreseeable = stop.PlannedAfterSlot || unforeseeable < late || late == 0;
        var cause = AddCause(CauseKind.SlotMissed, "", foreseeable, c => c with
        {
            Store = store.Entry.Id,
            Trip = trip.Id,
            Vehicle = trip.Vehicle.Entry.Id,
            Driver = trip.Driver.Entry.Id,
            Seconds = late,
            Parents = parents,
        });
        Log(EventKind.SlotMissed, e => e with
        {
            Trip = trip.Id,
            Vehicle = trip.Vehicle.Entry.Id,
            Store = store.Entry.Id,
            Seconds = late,
            Cause = cause,
        });
        var goodwill = Numbers.Goodwill;
        var loss = Math.Min(goodwill.MaxPerMiss, goodwill.SlotMissed + (goodwill.PerMinuteLate * late / 60.0));
        ChangeGoodwill(store, -loss * store.Owner.Personality.GoodwillFactor, cause);
        RefuseAll(trip, stop, cause);
    }

    private void RefuseAll(Trip trip, TripStop stop, int cause)
    {
        for (var line = 0; line < lines.Length; line++)
        {
            var cases = Batch.Total(stop.Cargo[line]);
            if (cases == 0)
            {
                continue;
            }

            Log(EventKind.DeliveryRefused, e => e with
            {
                Trip = trip.Id,
                Store = stop.Store.Entry.Id,
                Line = lines[line].Id,
                Cases = cases,
                Cause = cause,
            });
            var storeLine = stop.Store.Lines[line];
            if (storeLine.RefusalCause < 0 && storeLine.DueToday > 0)
            {
                storeLine.RefusalCause = cause;
            }
        }

        stop.State = StopState.Refused;
    }

    private void StartUnloading(Trip trip)
    {
        var stop = trip.Stops[trip.StopIndex];
        var store = stop.Store;
        if (!store.Entry.Receiving.Contains(GameTime.TimeOfDay(Now)))
        {
            var cause = AddCause(CauseKind.NoReceivingStaff, "", true, c => c with { Store = store.Entry.Id, Trip = trip.Id });
            RefuseAll(trip, stop, cause);
            NextLeg(trip);
            return;
        }

        var cages = StopCages(Enumerable.Range(0, lines.Length).Select(line => (line, Batch.Total(stop.Cargo[line]))));
        var (seconds, fromFatigue) = UnloadSeconds(trip.Driver, store, cages);
        if (fromFatigue > 0)
        {
            trip.Ledger.Add(AddCause(CauseKind.DriverFatigue, "", true, c => c with
            {
                Store = store.Entry.Id,
                Trip = trip.Id,
                Driver = trip.Driver.Entry.Id,
                Seconds = fromFatigue,
            }));
        }

        trip.Status = TripStatus.Unloading;
        stop.UnloadStart = Now;
        stop.UnloadEnd = Now + seconds;
        Schedule(stop.UnloadEnd, HappeningKind.TripStopDone, trip.Index);
    }

    private void FinishStop(Trip trip)
    {
        var stop = trip.Stops[trip.StopIndex];
        Deliver(trip, stop);
        stop.State = StopState.Delivered;
        NextLeg(trip);
    }

    private void NextLeg(Trip trip)
    {
        trip.StopIndex++;
        BeginLeg(trip);
    }

    // No legal route is left: a store it can't reach refuses nothing but gets nothing (its access hours are its slot
    // hours, so this is a missed slot); on the way back the van is taken off the road at once.
    private void Stuck(Trip trip)
    {
        if (trip.StopIndex < trip.Stops.Count)
        {
            MissSlot(trip, trip.Stops[trip.StopIndex]);
            NextLeg(trip);
        }
        else
        {
            ComeBack(trip);
        }
    }

    private void ComeBack(Trip trip)
    {
        AddLegCauses(trip);
        var returned = 0;
        foreach (var stop in trip.Stops)
        {
            for (var line = 0; line < stop.Cargo.Length; line++)
            {
                foreach (var batch in stop.Cargo[line])
                {
                    if (batch.Cases > 0)
                    {
                        returned += batch.Cases;
                        Batch.Insert(depot[line], new Batch(batch.Cases, batch.Expiry, BatchKind.Depot, Now, nextBatch++));
                    }
                }

                stop.Cargo[line].Clear();
            }
        }

        var km = trip.Metres / 1000;
        trip.Returned = Now;
        trip.Status = TripStatus.Back;
        trip.Vehicle.BusyTrip = -1;
        trip.Vehicle.BackSince = Now;
        if (trip.Vehicle.Type.RangeKm > 0)
        {
            trip.Vehicle.ChargeKm = Math.Max(0, trip.Vehicle.ChargeKm - km);
        }

        trip.Driver.BusyTrip = -1;
        trip.Driver.ShiftEnd = Now;
        Log(EventKind.TripReturned, e => e with
        {
            Trip = trip.Id,
            Vehicle = trip.Vehicle.Entry.Id,
            Driver = trip.Driver.Entry.Id,
            Cases = returned,
            Seconds = Now - trip.PlannedReturn,
        });
        Cost(MoneyKind.Distance, Math.Round((decimal)km * Content.CostPerKm(trip.Vehicle.Type.Power), 2), e => e with
        {
            Trip = trip.Id,
            Vehicle = trip.Vehicle.Entry.Id,
            Text = $"{km:0.0} km",
        });
        foreach (var waiting in trips.Where(t => t.Day == Day && !t.Deleted && t.Status == TripStatus.WaitingToLoad).ToList())
        {
            TryLoad(waiting);
        }
    }

    // The delay on the drive just ended, as root causes (§5.4): each traffic cause and incident's Shapley shares summed,
    // placed on the segment where it cost most; time gained and shares under the threshold are left out.
    private void AddLegCauses(Trip trip)
    {
        var drive = trip.Drives[^1];
        var totals = new List<(CauseKind Kind, string Incident, double Seconds, int Segment, double Most)>();
        foreach (var leg in drive.Legs)
        {
            for (var k = 0; k < leg.Delay.Count; k++)
            {
                var share = leg.Delay[k];
                var at = totals.FindIndex(t => t.Kind == share.Cause && t.Incident == share.IncidentId);
                if (at < 0)
                {
                    totals.Add((share.Cause, share.IncidentId, share.Seconds, leg.Segment, share.Seconds));
                }
                else
                {
                    var total = totals[at];
                    totals[at] = share.Seconds > total.Most
                        ? (total.Kind, total.Incident, total.Seconds + share.Seconds, leg.Segment, share.Seconds)
                        : total with { Seconds = total.Seconds + share.Seconds };
                }
            }
        }

        foreach (var (kind, incident, seconds, segment, _) in totals)
        {
            if (seconds < Numbers.Operations.MinDelayCauseSeconds || seconds <= 0)
            {
                continue;
            }

            var cause = AddCause(kind, "", kind != CauseKind.Accident, c => c with
            {
                Trip = trip.Id,
                Vehicle = trip.Vehicle.Entry.Id,
                Driver = trip.Driver.Entry.Id,
                Incident = incident,
                Segment = segment,
                Seconds = seconds,
            });
            trip.Ledger.Add(cause);
            Log(EventKind.DelayAccrued, e => e with
            {
                Trip = trip.Id,
                Vehicle = trip.Vehicle.Entry.Id,
                Segment = segment,
                Incident = incident,
                Seconds = (int)Math.Round(seconds),
                Cause = cause,
            });
        }
    }
}
