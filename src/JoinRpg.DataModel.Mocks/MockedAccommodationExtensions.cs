namespace JoinRpg.DataModel.Mocks;

public static class MockedAccommodationExtensions
{
    /// <summary>
    /// Группа проживающих, в которой состоит заявка, — по внешнему ключу (ADR022). Падает, если
    /// заявка не в группе.
    /// </summary>
    public static AccommodationRequest GetAccommodationGroup(this MockedProject mock, Claim claim)
        => mock.AccommodationRequests.Single(group => group.Id == claim.AccommodationRequest_Id);
}
