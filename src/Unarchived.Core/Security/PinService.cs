using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Unarchived.Core.Abstractions;
using Unarchived.Core.Rules;
using Unarchived.Core.Storage;

namespace Unarchived.Core.Security;

public enum PinOutcome
{
    Success,
    Wrong,
    LockedOut,
}

/// <summary>The answer to a PIN or security-answer check, with a message ready to show.</summary>
/// <param name="RevealedPin">Set only when Forgot PIN was answered correctly.</param>
public sealed record PinCheckResult(PinOutcome Outcome, string Message, TimeSpan? RetryAfter = null, string? RevealedPin = null)
{
    public bool Succeeded => Outcome == PinOutcome.Success;
}

/// <summary>PIN and security-question format rules (checklist 3.2).</summary>
public static partial class PinRules
{
    public const int AttemptsBeforeLock = 3;
    public static readonly TimeSpan LockDuration = TimeSpan.FromSeconds(60);
    public const int QuestionMax = 100;
    public const int AnswerMax = 100;

    public const string PinInvalid = "Your PIN must be exactly 4 digits.";
    public static readonly string QuestionInvalid = $"Enter a security question (1 to {QuestionMax} characters).";
    public static readonly string AnswerInvalid = $"Enter an answer (1 to {AnswerMax} characters).";
    public const string RecoveryNote = "You will need this to recover your PIN.";

    [GeneratedRegex("^[0-9]{4}$")]
    private static partial Regex FourDigits();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    public static bool IsValidPin(string? pin) => pin is not null && FourDigits().IsMatch(pin);

    public static string ValidatePin(string? pin) =>
        IsValidPin(pin) ? pin! : throw new RuleViolationException(PinInvalid, "Pin");

    public static string ValidateQuestion(string? question)
    {
        string q = (question ?? "").Trim();
        if (q.Length is 0 or > QuestionMax)
            throw new RuleViolationException(QuestionInvalid, "SecurityQuestion");
        return q;
    }

    public static string ValidateAnswer(string? answer)
    {
        string a = (answer ?? "").Trim();
        if (a.Length is 0 or > AnswerMax)
            throw new RuleViolationException(AnswerInvalid, "SecurityAnswer");
        return a;
    }

    /// <summary>Answers are compared ignoring case and extra spaces.</summary>
    public static string NormalizeAnswer(string? answer) =>
        Spaces().Replace((answer ?? "").Trim(), " ").ToLowerInvariant();
}

/// <summary>
/// The Owner-mode PIN, its security question, and both lockouts, kept in <c>pin.dat</c>
/// (encrypted with DPAPI). Three wrong PINs lock switching to Owner mode for 60 seconds; three
/// wrong answers lock Forgot PIN for 60 seconds. Lockouts are saved, so they survive a restart.
/// A missing or unreadable <c>pin.dat</c> means "not set up" (treated as first launch).
/// </summary>
public sealed class PinService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private readonly string _filePath;
    private readonly IDataProtector _protector;
    private readonly IClock _clock;
    private PinFileModel? _data;

    public PinService(string filePath, IDataProtector? protector = null, IClock? clock = null)
    {
        _filePath = Path.GetFullPath(filePath);
        _protector = protector ?? DpapiProtector.Instance;
        _clock = clock ?? SystemClock.Instance;
        _data = TryRead();
    }

    /// <summary>False on first launch, or when pin.dat is missing or unreadable.</summary>
    public bool IsSetUp => _data is not null;

    /// <summary>The security question, shown by Forgot PIN. Null when not set up.</summary>
    public string? SecurityQuestion => _data?.Question;

    /// <summary>Time left on the PIN lockout, or null when not locked.</summary>
    public TimeSpan? PinLockRemaining => Remaining(_data?.PinLockedUntil);

    /// <summary>Time left on the Forgot PIN lockout, or null when not locked.</summary>
    public TimeSpan? AnswerLockRemaining => Remaining(_data?.AnswerLockedUntil);

    /// <summary>Sets the PIN, question and answer for the first time (or after pin.dat was lost).</summary>
    public void SetUp(string? pin, string? question, string? answer)
    {
        _data = new PinFileModel
        {
            Pin = PinRules.ValidatePin(pin),
            Question = PinRules.ValidateQuestion(question),
            Answer = PinRules.ValidateAnswer(answer),
        };
        Write();
    }

    /// <summary>Checks the PIN for switching to Owner mode. Wrong tries count toward the lockout.</summary>
    public PinCheckResult VerifyPin(string? pin)
    {
        var data = RequireSetUp();
        if (PinLockRemaining is TimeSpan locked)
            return PinLocked(locked);

        if (pin == data.Pin)
        {
            ResetPinFailures(data);
            return new PinCheckResult(PinOutcome.Success, "");
        }

        data.PinFailures++;
        if (data.PinFailures >= PinRules.AttemptsBeforeLock)
        {
            data.PinFailures = 0;
            data.PinLockedUntil = _clock.UtcNow + PinRules.LockDuration;
            Write();
            return PinLocked(PinRules.LockDuration);
        }

        Write();
        int left = PinRules.AttemptsBeforeLock - data.PinFailures;
        return new PinCheckResult(PinOutcome.Wrong, $"Wrong PIN. {Tries(left)} left.");
    }

    /// <summary>
    /// Forgot PIN: a correct answer (ignoring case and extra spaces) reveals the PIN. Nothing is reset
    /// or deleted. Wrong answers count toward their own lockout.
    /// </summary>
    public PinCheckResult AnswerSecurityQuestion(string? answer)
    {
        var data = RequireSetUp();
        if (AnswerLockRemaining is TimeSpan locked)
            return AnswerLocked(locked);

        if (PinRules.NormalizeAnswer(answer) == PinRules.NormalizeAnswer(data.Answer))
        {
            if (data.AnswerFailures != 0 || data.AnswerLockedUntil is not null)
            {
                data.AnswerFailures = 0;
                data.AnswerLockedUntil = null;
                Write();
            }
            return new PinCheckResult(PinOutcome.Success, $"Your PIN is {data.Pin}.", RevealedPin: data.Pin);
        }

        data.AnswerFailures++;
        if (data.AnswerFailures >= PinRules.AttemptsBeforeLock)
        {
            data.AnswerFailures = 0;
            data.AnswerLockedUntil = _clock.UtcNow + PinRules.LockDuration;
            Write();
            return AnswerLocked(PinRules.LockDuration);
        }

        Write();
        int left = PinRules.AttemptsBeforeLock - data.AnswerFailures;
        return new PinCheckResult(PinOutcome.Wrong, $"That answer doesn't match. {Tries(left)} left.");
    }

    /// <summary>Changes the PIN. The current PIN is checked first, and a wrong one counts toward the lockout.</summary>
    public PinCheckResult ChangePin(string? currentPin, string? newPin)
    {
        string valid = PinRules.ValidatePin(newPin);
        var check = VerifyPin(currentPin);
        if (!check.Succeeded)
            return check;

        _data!.Pin = valid;
        Write();
        return new PinCheckResult(PinOutcome.Success, "PIN changed.");
    }

    /// <summary>Changes the security question and answer. The current PIN is checked first.</summary>
    public PinCheckResult ChangeSecurityQuestion(string? currentPin, string? question, string? answer)
    {
        string q = PinRules.ValidateQuestion(question);
        string a = PinRules.ValidateAnswer(answer);
        var check = VerifyPin(currentPin);
        if (!check.Succeeded)
            return check;

        _data!.Question = q;
        _data.Answer = a;
        Write();
        return new PinCheckResult(PinOutcome.Success, "Security question changed.");
    }

    // ---- Helpers --------------------------------------------------------------------------

    private PinFileModel RequireSetUp() =>
        _data ?? throw new InvalidOperationException("The PIN hasn't been set up yet.");

    private void ResetPinFailures(PinFileModel data)
    {
        if (data.PinFailures == 0 && data.PinLockedUntil is null)
            return;
        data.PinFailures = 0;
        data.PinLockedUntil = null;
        Write();
    }

    private TimeSpan? Remaining(DateTimeOffset? until)
    {
        if (until is not DateTimeOffset end)
            return null;
        TimeSpan left = end - _clock.UtcNow;
        return left > TimeSpan.Zero ? left : null;
    }

    private static PinCheckResult PinLocked(TimeSpan left) =>
        new(PinOutcome.LockedOut, $"Too many wrong PINs. Try again in {Seconds(left)}.", left);

    private static PinCheckResult AnswerLocked(TimeSpan left) =>
        new(PinOutcome.LockedOut, $"Too many wrong answers. Try again in {Seconds(left)}.", left);

    private static string Seconds(TimeSpan t)
    {
        int s = (int)Math.Ceiling(t.TotalSeconds);
        return s == 1 ? "1 second" : string.Create(CultureInfo.InvariantCulture, $"{s} seconds");
    }

    private static string Tries(int n) => n == 1 ? "1 try" : $"{n} tries";

    private PinFileModel? TryRead()
    {
        try
        {
            if (!File.Exists(_filePath))
                return null;
            byte[] json = _protector.Unprotect(File.ReadAllBytes(_filePath));
            var data = JsonSerializer.Deserialize<PinFileModel>(json, JsonOptions);
            if (data is null || !PinRules.IsValidPin(data.Pin)
                || string.IsNullOrWhiteSpace(data.Question) || string.IsNullOrWhiteSpace(data.Answer)
                || data.PinFailures < 0 || data.AnswerFailures < 0)
            {
                return null;
            }
            return data;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Accepted risk (checklist section 1): an unreadable pin.dat means "set up a new PIN".
            return null;
        }
    }

    private void Write()
    {
        byte[] json = JsonSerializer.SerializeToUtf8Bytes(_data, JsonOptions);
        AtomicFile.WriteAllBytes(_filePath, _protector.Protect(json));
    }

    private sealed class PinFileModel
    {
        public string Pin { get; set; } = "";
        public string Question { get; set; } = "";
        public string Answer { get; set; } = "";
        public int PinFailures { get; set; }
        public DateTimeOffset? PinLockedUntil { get; set; }
        public int AnswerFailures { get; set; }
        public DateTimeOffset? AnswerLockedUntil { get; set; }
    }
}
