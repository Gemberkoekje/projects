using System.Text.Json.Serialization;

namespace GemberMarket.Core.Commands;

/// <summary>
/// Something the player asks for (BUILD_BRIEF §5.3). <see cref="Game.GameSession.Handle"/> checks it against the rules and
/// returns the events it caused or the reasons it was refused. Accepted commands go into the save, stamped with the game
/// time, so a replay can repeat them.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(CreateTrip), "createTrip")]
[JsonDerivedType(typeof(AddStop), "addStop")]
[JsonDerivedType(typeof(MoveStop), "moveStop")]
[JsonDerivedType(typeof(RemoveStop), "removeStop")]
[JsonDerivedType(typeof(SetLoad), "setLoad")]
[JsonDerivedType(typeof(SetDeparture), "setDeparture")]
[JsonDerivedType(typeof(AssignDriver), "assignDriver")]
[JsonDerivedType(typeof(DeleteTrip), "deleteTrip")]
[JsonDerivedType(typeof(OrderDepotStock), "orderDepotStock")]
[JsonDerivedType(typeof(StartDay), "startDay")]
[JsonDerivedType(typeof(SetAutoPause), "setAutoPause")]
[JsonDerivedType(typeof(EndDay), "endDay")]
[JsonDerivedType(typeof(NextDay), "nextDay")]
public abstract record GameCommand;
