using JoinRpg.WebPortal.Managers.Projects;

namespace JoinRpg.WebPortal.Managers.Test.Projects;

/// <summary>
/// Каждое значение доменных enum'ов поля переводится в контракт x-game-api с тем же именем:
/// новое доменное значение без маппинга уронит тест, а не запрос клиента.
/// </summary>
public class ProjectFieldApiMapperTests
{
    public static TheoryData<FieldBoundTo> BoundToValues => [.. Enum.GetValues<FieldBoundTo>()];
    public static TheoryData<MandatoryStatus> MandatoryStatusValues => [.. Enum.GetValues<MandatoryStatus>()];
    public static TheoryData<ProjectFieldVisibility> VisibilityValues => [.. Enum.GetValues<ProjectFieldVisibility>()];
    public static TheoryData<ProjectFieldEditAccess> EditAccessValues => [.. Enum.GetValues<ProjectFieldEditAccess>()];

    [Theory]
    [MemberData(nameof(BoundToValues))]
    public void MapBoundTo_MapsEveryValue(FieldBoundTo value)
        => ProjectFieldApiMapper.MapBoundTo(value).ToString().ShouldBe(value.ToString());

    [Theory]
    [MemberData(nameof(MandatoryStatusValues))]
    public void MapMandatoryStatus_MapsEveryValue(MandatoryStatus value)
        => ProjectFieldApiMapper.MapMandatoryStatus(value).ToString().ShouldBe(value.ToString());

    [Theory]
    [MemberData(nameof(VisibilityValues))]
    public void MapVisibility_MapsEveryValue(ProjectFieldVisibility value)
        => ProjectFieldApiMapper.MapVisibility(value).ToString().ShouldBe(value.ToString());

    [Theory]
    [MemberData(nameof(EditAccessValues))]
    public void MapEditAccess_MapsEveryValue(ProjectFieldEditAccess value)
        => ProjectFieldApiMapper.MapEditAccess(value).ToString().ShouldBe(value.ToString());
}
