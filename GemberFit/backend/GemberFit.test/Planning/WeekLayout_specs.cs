namespace GemberFit.test.Planning;

public sealed class WeekLayout_specs
{
    private const bool Dry = true;

    private const bool Wet = false;

    private const bool S = true;

    private const bool W = false;

    [Test]
    public void the_de_bilt_week_has_its_three_wet_days_for_strength_and_walks_on_the_dry_ones()
    {
        WeekLayout.Lay([Dry, Dry, Wet, Wet, Dry, Dry, Wet], strengthLeft: 3).Should().Equal(W, W, S, S, W, W, S);
    }

    [Test]
    public void a_dry_week_gets_strength_on_wednesday_friday_and_sunday()
    {
        WeekLayout.Lay([Dry, Dry, Dry, Dry, Dry, Dry, Dry], strengthLeft: 3).Should().Equal(W, W, S, W, S, W, S);
    }

    [Test]
    public void a_wet_week_is_all_strength_even_beyond_the_target()
    {
        WeekLayout.Lay([Wet, Wet, Wet, Wet, Wet, Wet, Wet], strengthLeft: 3).Should().Equal(S, S, S, S, S, S, S);
    }

    [Test]
    public void on_friday_with_three_to_do_the_strength_sessions_only_just_fit()
    {
        WeekLayout.Lay([Dry, Dry, Dry], strengthLeft: 3).Should().Equal(S, S, S);
    }

    [Test]
    public void on_wednesday_with_three_to_do_in_a_dry_week_strength_skips_a_day_each_time()
    {
        WeekLayout.Lay([Dry, Dry, Dry, Dry, Dry], strengthLeft: 3).Should().Equal(S, W, S, W, S);
    }

    [Test]
    public void with_more_to_do_than_days_left_every_day_is_strength()
    {
        WeekLayout.Lay([Dry, Dry], strengthLeft: 3).Should().Equal(S, S);
    }

    [Test]
    public void with_the_target_met_only_wet_days_are_strength()
    {
        WeekLayout.Lay([Dry, Wet, Dry], strengthLeft: 0).Should().Equal(W, S, W);
    }

    [Test]
    public void an_extra_strength_day_goes_where_it_makes_the_fewest_days_in_a_row_then_late()
    {
        WeekLayout.Lay([Wet, Wet, Wet, Wet, Dry, Dry, Dry], strengthLeft: 5).Should().Equal(S, S, S, S, W, W, S);
    }

    [Test]
    public void no_days_lay_out_as_nothing()
    {
        WeekLayout.Lay([], strengthLeft: 3).Should().BeEmpty();
    }

    [Test]
    public void more_than_a_week_is_refused()
    {
        var eight = Enumerable.Repeat(Dry, 8).ToArray();

        FluentActions.Invoking(() => WeekLayout.Lay(eight, 3)).Should().Throw<ArgumentOutOfRangeException>();
    }
}
