using Unarchived.Core.Models;

namespace Unarchived.App.Pages;

/// <summary>What pages can ask the main window to do.</summary>
public interface INavigator
{
    void Navigate(PageKind page);

    void OpenExhibitEditor(Exhibit exhibit);

    void StartShowcase(Exhibit exhibit);

    /// <summary>"+ New exhibit": asks for a name, creates the exhibit, and opens it in the editor.</summary>
    void CreateExhibit();
}
