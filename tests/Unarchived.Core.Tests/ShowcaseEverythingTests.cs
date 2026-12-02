using Unarchived.Core.Rules;
using Unarchived.Core.Services;

namespace Unarchived.Core.Tests;

/// <summary>"Showcase everything" (sidebar Showcase and the attract loop) and its Most loved.</summary>
public class ShowcaseEverythingTests : IDisposable
{
    private readonly ServiceFixture _f = new();

    public void Dispose() => _f.Dispose();

    [Fact]
    public void Plays_every_exhibits_photos_in_gallery_order()
    {
        var a = _f.NewExhibit("A");
        _f.NewExhibit("Empty");
        var b = _f.NewExhibit("B");
        var pa = _f.AddPhotos(a, 2);
        var pb = _f.AddPhotos(b, 3);

        var player = _f.Service.StartShowcaseAll();

        Assert.Equal(pa.Concat(pb), player.Items);
        Assert.True(_f.Service.CanShowcaseAll);
    }

    [Fact]
    public void Skips_missing_photos_and_hidden_exhibits_for_visitors()
    {
        var shown = _f.NewExhibit("Shown");
        var hidden = _f.NewExhibit("Hidden");
        var ps = _f.AddPhotos(shown, 2);
        var ph = _f.AddPhotos(hidden, 3);
        _f.MakeMissing(ps[0]);
        _f.MakeMissing(ph[0]);
        _f.MakeMissing(ph[1]);

        Assert.Equal([ps[1], ph[2]], _f.Service.StartShowcaseAll().Items);

        _f.ToExhibitMode();
        Assert.Equal([ps[1]], _f.Service.StartShowcaseAll().Items);
    }

    [Fact]
    public void Nothing_to_show_is_refused_with_a_clear_message()
    {
        _f.NewExhibit("Empty");
        Assert.False(_f.Service.CanShowcaseAll);
        var ex = Assert.Throws<RuleViolationException>(() => _f.Service.StartShowcaseAll());
        Assert.Equal(RuleMessages.NothingToShowcase, ex.Message);
    }

    [Fact]
    public void Most_loved_across_everything_is_the_top_5_from_all_exhibits()
    {
        var a = _f.NewExhibit("A");
        var b = _f.NewExhibit("B");
        var pa = _f.AddPhotos(a, 4);
        var pb = _f.AddPhotos(b, 3);
        int[] ha = [1, 0, 6, 2];
        int[] hb = [9, 3, 4];
        for (int i = 0; i < pa.Count; i++) _f.Heart(pa[i], ha[i]);
        for (int i = 0; i < pb.Count; i++) _f.Heart(pb[i], hb[i]);

        var loved = _f.Service.GetMostLovedAll();

        Assert.Equal([pb[0], pa[2], pb[2], pb[1], pa[3]], loved.Photos);
        Assert.Equal(25, loved.TotalHearts);
        Assert.Equal("25 hearts across all exhibits", loved.TotalText);
        Assert.Equal("16 hearts across this exhibit", _f.Service.GetMostLoved(b).TotalText);
    }

    [Fact]
    public void Attract_loop_is_on_by_default_and_saved_when_turned_off()
    {
        Assert.True(_f.Service.Gallery.Settings.AttractLoopEnabled);
        _f.Service.SetAttractLoopEnabled(false);
        Assert.False(_f.Restart().Gallery.Settings.AttractLoopEnabled);
    }
}
