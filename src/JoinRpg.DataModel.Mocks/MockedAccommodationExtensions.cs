namespace JoinRpg.DataModel.Mocks;

public static class MockedAccommodationExtensions
{
    /// <summary>
    /// Группа проживающих, в которой состоит заявка, — по внешнему ключу (ADR022). Падает, если
    /// заявка не в группе.
    /// </summary>
    public static AccommodationRequest GetAccommodationGroup(this MockedProject mock, Claim claim)
        => mock.AccommodationRequests.Single(group => group.Id == claim.AccommodationRequest_Id);

    /// <summary>Тип проживания, выбранный группой, — по внешнему ключу (ADR022).</summary>
    public static ProjectAccommodationType GetGroupType(this MockedProject mock, AccommodationRequest group)
        => mock.AccommodationTypes.Single(type => type.Id == group.AccommodationTypeId);

    /// <summary>Заявки игроков, состоящие в группе, — по внешнему ключу (ADR022).</summary>
    public static IEnumerable<Claim> GetGroupClaims(this MockedProject mock, AccommodationRequest group)
        => mock.Project.Claims.Where(claim => claim.AccommodationRequest_Id == group.Id);
}
