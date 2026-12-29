using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Characters;

namespace JoinRpg.Domain.Test;

public class ProjectFieldTypeTests
{
    [Theory]
    [ClassData(typeof(EnumTheoryDataGenerator<ProjectFieldType>))]
    public void PricingDecided(ProjectFieldType projectFieldType) => Should.NotThrow(() => projectFieldType.SupportsPricing());

    [Theory]
    [ClassData(typeof(EnumTheoryDataGenerator<ProjectFieldType>))]
    public void PricingOnFieldDecided(ProjectFieldType projectFieldType) => Should.NotThrow(() => projectFieldType.SupportsPricingOnField());

    [Theory]
    [ClassData(typeof(EnumTheoryDataGenerator<ProjectFieldType>))]
    public void HasValuesListDecided(ProjectFieldType projectFieldType) => Should.NotThrow(() => projectFieldType.HasValuesList());

    [Theory]
    [ClassData(typeof(EnumTheoryDataGenerator<ProjectFieldType>))]
    public void ShouldBeAbleToCalculatePricing(ProjectFieldType projectFieldType)
    {
        var field = new ProjectFieldInfo(new ProjectFieldIdentification(new ProjectIdentification(-1), -1), "", projectFieldType, FieldBoundTo.Character, new ProjectFieldVariant[] { }, null!, 1, ProjectFieldEditAccess.Player, MandatoryStatus.Optional, false, true, null!, null!, null!, false, new ProjectFieldSettings(null, null), null, ProjectFieldVisibility.PlayerAndMaster, null, WasEverUsed: false, ProjectTimeZone: TimeZoneInfo.Utc,
            Marks: new CreateUpdateMarksInfo(DateTime.UnixEpoch, null, DateTime.UnixEpoch, null));
        var fieldWithValue = new FieldWithValue(field, null);
        _ = Should.NotThrow(fieldWithValue.GetCurrentFee);
    }
}
