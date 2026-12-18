-- Versioned SQL migration: safe to run after the EF Core initial baseline.
CREATE INDEX IF NOT EXISTS IX_TaskAttempts_Profile_Topic_Created
    ON TaskAttempts (ProfileId, TopicId, CreatedUtc);
CREATE INDEX IF NOT EXISTS IX_ErrorEntries_Profile_NextReview
    ON ErrorEntries (ProfileId, NextReviewUtc)
    WHERE NextReviewUtc IS NOT NULL;
CREATE INDEX IF NOT EXISTS IX_CalendarEntries_Profile_Date_Completed
    ON CalendarEntries (ProfileId, ScheduledDate, IsCompleted);
