using CcmWeb.Helpers;
using CcmWeb.Models.ViewModels;

namespace CcmWeb.Tests;

/// <summary>
/// The pure rules of the care screens: a satisfaction score belongs to a Survey and the next
/// appointment may not be before the care date. The database repeats both; these tests cover the
/// copy the form and the service use before the row is sent.
/// </summary>
public class CareRulesTests
{
    [Theory]
    [InlineData(true, (byte)4, (byte)4)]
    [InlineData(true, null, null)]
    [InlineData(false, (byte)4, null)]
    [InlineData(false, (byte)1, null)]
    public void A_score_is_kept_only_for_a_survey(bool requiresSurvey, byte? score, byte? expected) =>
        Assert.Equal(expected, CareRules.NormaliseScore(requiresSurvey, score));

    [Theory]
    [InlineData(true, (byte)1, true)]
    [InlineData(true, (byte)5, true)]
    [InlineData(true, null, true)]
    [InlineData(true, (byte)0, false)]
    [InlineData(true, (byte)6, false)]
    [InlineData(false, (byte)5, false)]
    [InlineData(false, null, true)]
    public void The_score_range_and_type_match_the_check_constraint(
        bool requiresSurvey, byte? score, bool valid) =>
        Assert.Equal(valid, CareRules.ScoreIsValid(requiresSurvey, score));

    [Fact]
    public void An_empty_next_appointment_is_allowed()
    {
        var today = new DateOnly(2026, 10, 20);

        Assert.True(CareRules.AppointmentIsValid(today, null));
    }

    [Fact]
    public void A_next_appointment_before_the_care_date_is_rejected()
    {
        var today = new DateOnly(2026, 10, 20);

        Assert.True(CareRules.AppointmentIsValid(today, today));
        Assert.True(CareRules.AppointmentIsValid(today, today.AddDays(1)));
        Assert.False(CareRules.AppointmentIsValid(today, today.AddDays(-1)));
    }

    [Fact]
    public void A_care_form_with_a_score_on_another_type_is_invalid()
    {
        var model = new CareFormViewModel
        {
            CustomerId = 1,
            CareType = WorkConstants.CareTypes.Renewal,
            SatisfactionScore = 3,
            CareTypes =
            [
                new CareTypeOption(WorkConstants.CareTypes.Renewal, RequiresSurvey: false),
                new CareTypeOption(WorkConstants.CareTypes.Survey, RequiresSurvey: true)
            ]
        };

        var results = new List<System.ComponentModel.DataAnnotations.ValidationResult>();
        var valid = System.ComponentModel.DataAnnotations.Validator.TryValidateObject(
            model, new System.ComponentModel.DataAnnotations.ValidationContext(model), results, true);

        Assert.False(valid);
        Assert.Contains(results, r => r.ErrorMessage == "Validation_SurveyScoreInvalid");
    }

    [Fact]
    public void A_care_form_rejects_a_next_appointment_before_today()
    {
        var model = new CareFormViewModel
        {
            CustomerId = 1,
            CareType = WorkConstants.CareTypes.Survey,
            SatisfactionScore = 5,
            NextAppointmentDate = DateOnly.FromDateTime(DateTime.Today).AddDays(-1),
            CareTypes = [new CareTypeOption(WorkConstants.CareTypes.Survey, RequiresSurvey: true)]
        };

        var results = new List<System.ComponentModel.DataAnnotations.ValidationResult>();
        var valid = System.ComponentModel.DataAnnotations.Validator.TryValidateObject(
            model, new System.ComponentModel.DataAnnotations.ValidationContext(model), results, true);

        Assert.False(valid);
        Assert.Contains(results, r => r.ErrorMessage == "Error_NextAppointmentBeforeCare");
    }
}
