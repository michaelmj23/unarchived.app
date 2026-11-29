using Unarchived.Core.Rules;
using Unarchived.Core.Security;
using Unarchived.Core.Storage;

namespace Unarchived.Core.Tests;

public class PinServiceTests : IDisposable
{
    private readonly TempFolder _temp = new();
    private readonly FakeClock _clock = new();

    public void Dispose() => _temp.Dispose();

    private string PinFile => _temp.Combine("pin.dat");

    private PinService Service() => new(PinFile, DpapiProtector.Instance, _clock);

    private PinService SetUpService()
    {
        var s = Service();
        s.SetUp("1234", "First camera?", "Pentax K1000");
        return s;
    }

    // ---- Setup and format ----

    [Fact]
    public void Missing_pin_file_means_first_launch()
    {
        Assert.False(Service().IsSetUp);
    }

    [Fact]
    public void Unreadable_pin_file_means_first_launch()
    {
        File.WriteAllText(PinFile, "garbage");
        Assert.False(Service().IsSetUp);
    }

    [Fact]
    public void Setup_is_saved_and_survives_a_restart()
    {
        SetUpService();
        var restarted = Service();
        Assert.True(restarted.IsSetUp);
        Assert.Equal("First camera?", restarted.SecurityQuestion);
        Assert.True(restarted.VerifyPin("1234").Succeeded);
    }

    [Fact]
    public void Pin_file_is_encrypted()
    {
        SetUpService();
        string text = System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(PinFile));
        Assert.DoesNotContain("1234", text);
        Assert.DoesNotContain("Pentax", text);
    }

    [Theory]
    [InlineData("0000")]
    [InlineData("1234")]
    [InlineData("9876")]
    public void Four_digit_pins_are_accepted(string pin)
    {
        Service().SetUp(pin, "q", "a");
    }

    [Theory]
    [InlineData("123")]
    [InlineData("12345")]
    [InlineData("12a4")]
    [InlineData("abcd")]
    [InlineData(" 1234")]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("１２３４")] // full-width digits
    public void Other_pins_are_rejected(string? pin)
    {
        var ex = Assert.Throws<RuleViolationException>(() => Service().SetUp(pin, "q", "a"));
        Assert.Equal(PinRules.PinInvalid, ex.Message);
        Assert.False(File.Exists(PinFile));
    }

    [Theory]
    [InlineData("", "answer")]
    [InlineData("   ", "answer")]
    [InlineData("question", "")]
    [InlineData("question", "  ")]
    public void Security_question_and_answer_are_required(string question, string answer)
    {
        Assert.Throws<RuleViolationException>(() => Service().SetUp("1234", question, answer));
    }

    [Fact]
    public void Question_and_answer_are_limited_to_100_characters()
    {
        Service().SetUp("1234", new string('q', 100), new string('a', 100));
        Assert.Throws<RuleViolationException>(() => Service().SetUp("1234", new string('q', 101), "a"));
        Assert.Throws<RuleViolationException>(() => Service().SetUp("1234", "q", new string('a', 101)));
    }

    // ---- PIN checks and lockout ----

    [Fact]
    public void Wrong_pin_is_refused_with_tries_left()
    {
        var s = SetUpService();
        var r = s.VerifyPin("0000");
        Assert.Equal(PinOutcome.Wrong, r.Outcome);
        Assert.Equal("Wrong PIN. 2 tries left.", r.Message);
        Assert.Equal("Wrong PIN. 1 try left.", s.VerifyPin("1111").Message);
    }

    [Fact]
    public void Three_wrong_pins_lock_for_60_seconds()
    {
        var s = SetUpService();
        s.VerifyPin("0000");
        s.VerifyPin("0000");
        var third = s.VerifyPin("0000");

        Assert.Equal(PinOutcome.LockedOut, third.Outcome);
        Assert.Equal("Too many wrong PINs. Try again in 60 seconds.", third.Message);

        // Even the right PIN is refused while locked.
        _clock.Advance(TimeSpan.FromSeconds(59));
        var stillLocked = s.VerifyPin("1234");
        Assert.Equal(PinOutcome.LockedOut, stillLocked.Outcome);
        Assert.Equal("Too many wrong PINs. Try again in 1 second.", stillLocked.Message);

        _clock.Advance(TimeSpan.FromSeconds(1));
        Assert.True(s.VerifyPin("1234").Succeeded);
        Assert.Null(s.PinLockRemaining);
    }

    [Fact]
    public void After_a_lock_expires_you_get_three_fresh_tries()
    {
        var s = SetUpService();
        for (int i = 0; i < 3; i++)
            s.VerifyPin("0000");
        _clock.Advance(TimeSpan.FromSeconds(61));

        Assert.Equal(PinOutcome.Wrong, s.VerifyPin("0000").Outcome);
        Assert.Equal(PinOutcome.Wrong, s.VerifyPin("0000").Outcome);
        Assert.Equal(PinOutcome.LockedOut, s.VerifyPin("0000").Outcome);
    }

    [Fact]
    public void A_correct_pin_resets_the_wrong_count()
    {
        var s = SetUpService();
        s.VerifyPin("0000");
        s.VerifyPin("0000");
        Assert.True(s.VerifyPin("1234").Succeeded);
        Assert.Equal("Wrong PIN. 2 tries left.", s.VerifyPin("0000").Message);
    }

    [Fact]
    public void Lockout_survives_a_restart()
    {
        var s = SetUpService();
        for (int i = 0; i < 3; i++)
            s.VerifyPin("0000");

        _clock.Advance(TimeSpan.FromSeconds(20));
        var restarted = Service();

        var r = restarted.VerifyPin("1234");
        Assert.Equal(PinOutcome.LockedOut, r.Outcome);
        Assert.Equal(TimeSpan.FromSeconds(40), restarted.PinLockRemaining);

        _clock.Advance(TimeSpan.FromSeconds(40));
        Assert.True(Service().VerifyPin("1234").Succeeded);
    }

    [Fact]
    public void Wrong_count_survives_a_restart()
    {
        var s = SetUpService();
        s.VerifyPin("0000");
        s.VerifyPin("0000");
        Assert.Equal(PinOutcome.LockedOut, Service().VerifyPin("0000").Outcome);
    }

    // ---- Forgot PIN ----

    [Theory]
    [InlineData("Pentax K1000")]
    [InlineData("pentax k1000")]
    [InlineData("  PENTAX   K1000 ")]
    public void Correct_answer_ignoring_case_and_extra_spaces_shows_the_pin(string answer)
    {
        var r = SetUpService().AnswerSecurityQuestion(answer);
        Assert.True(r.Succeeded);
        Assert.Equal("1234", r.RevealedPin);
        Assert.Equal("Your PIN is 1234.", r.Message);
    }

    [Fact]
    public void Wrong_answer_is_refused_and_reveals_nothing()
    {
        var r = SetUpService().AnswerSecurityQuestion("Canon AE-1");
        Assert.Equal(PinOutcome.Wrong, r.Outcome);
        Assert.Null(r.RevealedPin);
        Assert.Equal("That answer doesn't match. 2 tries left.", r.Message);
    }

    [Fact]
    public void Three_wrong_answers_lock_forgot_pin_for_60_seconds_and_survive_restart()
    {
        var s = SetUpService();
        s.AnswerSecurityQuestion("x");
        s.AnswerSecurityQuestion("y");
        var third = s.AnswerSecurityQuestion("z");
        Assert.Equal(PinOutcome.LockedOut, third.Outcome);
        Assert.Equal("Too many wrong answers. Try again in 60 seconds.", third.Message);

        _clock.Advance(TimeSpan.FromSeconds(30));
        var restarted = Service();
        Assert.Equal(PinOutcome.LockedOut, restarted.AnswerSecurityQuestion("Pentax K1000").Outcome);

        _clock.Advance(TimeSpan.FromSeconds(30));
        Assert.True(restarted.AnswerSecurityQuestion("Pentax K1000").Succeeded);
    }

    [Fact]
    public void Answer_lockout_and_pin_lockout_are_separate()
    {
        var s = SetUpService();
        for (int i = 0; i < 3; i++)
            s.AnswerSecurityQuestion("wrong");
        Assert.True(s.VerifyPin("1234").Succeeded);

        for (int i = 0; i < 3; i++)
            s.VerifyPin("0000");
        _clock.Advance(TimeSpan.FromSeconds(61));
        Assert.True(s.AnswerSecurityQuestion("Pentax K1000").Succeeded);
    }

    [Fact]
    public void Forgot_pin_does_not_change_or_reset_anything()
    {
        var s = SetUpService();
        s.AnswerSecurityQuestion("Pentax K1000");
        var restarted = Service();
        Assert.True(restarted.IsSetUp);
        Assert.True(restarted.VerifyPin("1234").Succeeded);
    }

    // ---- Changing PIN and question ----

    [Fact]
    public void Change_pin_requires_the_current_pin()
    {
        var s = SetUpService();
        var refused = s.ChangePin("9999", "5678");
        Assert.Equal(PinOutcome.Wrong, refused.Outcome);
        Assert.True(Service().VerifyPin("1234").Succeeded);

        Assert.True(s.ChangePin("1234", "5678").Succeeded);
        var next = Service();
        Assert.True(next.VerifyPin("5678").Succeeded);
        Assert.Equal(PinOutcome.Wrong, next.VerifyPin("1234").Outcome);
    }

    [Fact]
    public void Change_pin_rejects_a_bad_new_pin_without_counting_a_try()
    {
        var s = SetUpService();
        Assert.Throws<RuleViolationException>(() => s.ChangePin("1234", "12"));
        Assert.Equal("Wrong PIN. 2 tries left.", s.VerifyPin("0000").Message);
    }

    [Fact]
    public void Wrong_current_pin_on_change_counts_toward_the_lockout()
    {
        var s = SetUpService();
        s.ChangePin("0000", "5678");
        s.ChangePin("0000", "5678");
        Assert.Equal(PinOutcome.LockedOut, s.ChangePin("0000", "5678").Outcome);
    }

    [Fact]
    public void Change_security_question_requires_the_current_pin()
    {
        var s = SetUpService();
        Assert.False(s.ChangeSecurityQuestion("0000", "Hometown?", "Cebu").Succeeded);
        Assert.Equal("First camera?", Service().SecurityQuestion);

        Assert.True(s.ChangeSecurityQuestion("1234", "Hometown?", "Cebu").Succeeded);
        var next = Service();
        Assert.Equal("Hometown?", next.SecurityQuestion);
        Assert.True(next.AnswerSecurityQuestion("cebu").Succeeded);
        Assert.False(next.AnswerSecurityQuestion("Pentax K1000").Succeeded);
    }

    // ---- Missing pin file keeps the gallery ----

    [Fact]
    public void Missing_pin_file_is_first_launch_but_gallery_data_is_kept()
    {
        var paths = new AppPaths(_temp.Path);
        var gallery = new Models.Gallery();
        gallery.CreateExhibit("Keep me");
        new GalleryStore(paths.GalleryFile, DpapiProtector.Instance, _clock).Save(gallery);
        new PinService(paths.PinFile, DpapiProtector.Instance, _clock).SetUp("1234", "q", "a");

        File.Delete(paths.PinFile);

        Assert.False(new PinService(paths.PinFile, DpapiProtector.Instance, _clock).IsSetUp);
        var loaded = new GalleryStore(paths.GalleryFile, DpapiProtector.Instance, _clock).Load();
        Assert.Equal(["Keep me"], loaded.Gallery.Exhibits.Select(e => e.Name));
    }
}
