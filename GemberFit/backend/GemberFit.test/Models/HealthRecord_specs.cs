namespace GemberFit.test.Models;

public sealed class HealthRecord_specs
{
    [Test]
    public void a_record_needs_an_id_and_an_origin()
    {
        var record = Fixtures.Resting() with { Id = " ", Origin = string.Empty };

        record.Validate().Errors.Select(error => error.PropertyName).Should().BeEquivalentTo(nameof(HealthRecord.Id), nameof(HealthRecord.Origin));
    }

    [Test]
    public void a_record_may_not_end_before_it_starts()
    {
        var record = Fixtures.Sleep() with { End = Fixtures.Morning.AddHours(-10) };

        record.Validate().IsValid.Should().BeFalse();
    }

    [Test]
    public void odd_values_are_kept_for_the_model_to_judge()
    {
        var record = Fixtures.HeartRate("hr-odd", 30, 250);

        record.Validate().IsValid.Should().BeTrue();
    }
}
