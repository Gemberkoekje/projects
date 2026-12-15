using GemberMarket.Core.Commands;
using static GemberMarket.Core.Tests.TestGame;

namespace GemberMarket.Core.Tests;

/// <summary>The session as a frame source (BUILD_BRIEF §5.7): vans drawn where the simulation has them.</summary>
public sealed class SessionFrameTests
{
    [Fact]
    public void AVanIsOnTheMapOnlyWhileItIsOutAndOpensItsDoorsToUnload()
    {
        var session = Baseline.Start();
        session.Trip("07:30", ("oosterwijk", session.Due("oosterwijk")), ("noordijk", session.Due("noordijk")));
        session.Ok(new StartDay());
        var buffer = session.CreateBuffer();
        Assert.Equal("van-1", buffer.VehicleInfos.Single().Id);
        Assert.Equal(session.Content.Map.SegmentCount, buffer.Segments.Length);

        session.Fill(buffer, session.Now);
        Assert.False(buffer.Vehicles[0].OnMap);

        var onMap = 0;
        var doorsOpen = 0;
        while (!session.AllTripsBack)
        {
            session.Advance(session.Now + 5);
            session.Fill(buffer, session.Now + 0.5);
            var frame = buffer.Vehicles[0];
            if (frame.OnMap)
            {
                onMap++;
                doorsOpen += frame.DoorsOpen ? 1 : 0;
                Assert.InRange(frame.Fraction, 0, 1);
                Assert.InRange(frame.Segment, 0, session.Content.Map.SegmentCount - 1);
            }
        }

        Assert.True(onMap > 0);
        Assert.True(doorsOpen > 0);
        session.Fill(buffer, session.Now);
        Assert.False(buffer.Vehicles[0].OnMap);
    }

    [Fact]
    public void FillingTheBufferAllocatesNothing()
    {
        var session = Baseline.Start();
        session.Trip("07:30", ("oosterwijk", session.Due("oosterwijk")));
        session.Ok(new StartDay());
        session.Advance(At("07:45"));
        var buffer = session.CreateBuffer();
        session.Fill(buffer, session.Now);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++)
        {
            session.Fill(buffer, session.Now + (i * 0.1));
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
