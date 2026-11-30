namespace Hookd.Domain.Enums.Webhook;

public enum HookStatus
{
    Pending,

    /// <summary>
    /// Excluded from normal selection; abandoned attempts require recovery.
    /// </summary>
    InProgress,

    /// <summary>
    /// Eligible only when NextAttemptAt is due and attempts remain.
    /// </summary>
    Retrying,

    Succeeded,

    /// <summary>
    /// Terminal after a permanent HTTP error or exhausted attempts.
    /// </summary>
    Failed
}
