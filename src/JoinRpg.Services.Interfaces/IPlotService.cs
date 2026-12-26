using JoinRpg.DomainTypes.Plots;

namespace JoinRpg.Services.Interfaces;

public interface IPlotService
{
    Task<PlotFolderIdentification> CreatePlotFolder(ProjectIdentification projectId, string masterTitle, string todo);
    Task EditPlotFolder(PlotFolderIdentification plotFolderId, string plotFolderMasterTitle, string todoField);

    Task<PlotVersionIdentification> CreatePlotElement(PlotFolderIdentification plotFolderId, string content, string todoField,
      IReadOnlyCollection<CharacterGroupIdentification> targetGroups, IReadOnlyCollection<CharacterIdentification> targetChars, PlotElementType elementType, bool isMasterOnly,
      ProjectRolesListIdentification? projectRolesListId = null);

    Task DeleteFolder(int projectId, int plotFolderId);
    Task DeleteElement(PlotElementIdentification plotElementId);

    Task EditPlotElement(PlotElementIdentification plotelementid, string contents, string todoField,
      IReadOnlyCollection<CharacterGroupIdentification> targetGroups, IReadOnlyCollection<CharacterIdentification> targetChars, bool isMasterOnly,
      ProjectRolesListIdentification? projectRolesListId = null);

    Task PublishElementVersion(PlotVersionIdentification version, bool sendNotification, string? commentText);

    Task UnPublishElement(PlotElementIdentification element);

    Task EditPlotElementText(PlotElementIdentification plotelementid, string content, string todoField);
    Task<IReadOnlyList<PlotFolderIdentification>> ReorderPlots(PlotFolderIdentification plotFolderId, PlotFolderIdentification? afterPlotFolderId);
    Task<IReadOnlyList<PlotElementIdentification>> ReorderPlotByChar(CharacterIdentification characterIdentification, PlotElementIdentification targetId, PlotElementIdentification? afterId);
    Task<IReadOnlyList<PlotElementIdentification>> ReorderPlotElements(PlotElementIdentification plotElementId, PlotElementIdentification? afterPlotElementId);
}
