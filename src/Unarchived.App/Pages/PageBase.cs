using Unarchived.App.Theming;
using Unarchived.Core.Services;

namespace Unarchived.App.Pages;

/// <summary>The screens shown in the main window's content area.</summary>
public enum PageKind
{
    Home,
    Showcase,
    Profile,
    Settings,
}

/// <summary>Base for content pages. Pages read through the service and change data only through it.</summary>
public class PageBase : UserControl
{
    public PageBase(GalleryService service)
    {
        Service = service;
        Dock = DockStyle.Fill;
        Font = Fonts.Body;
        Padding = new Padding(36, 28, 36, 28);
        AutoScroll = true;
    }

    protected GalleryService Service { get; }

    /// <summary>Called each time the page is shown.</summary>
    public virtual void OnNavigatedTo()
    {
    }

    /// <summary>Called when the app switches between Owner and Exhibit mode.</summary>
    public virtual void OnModeChanged()
    {
    }

    /// <summary>Called after any saved change, so counts and lists stay current.</summary>
    public virtual void OnGalleryChanged()
    {
    }
}
