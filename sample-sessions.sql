-- Adds the sample sessions and reviews to a database that already exists.
-- (A brand new database gets them from Data/DbSeeder.cs, so you don't need this there.)
-- Run it in SSMS after the other update scripts. It's safe to run again.
USE KapwaTuro;
SET XACT_ABORT ON;
BEGIN TRANSACTION;

DECLARE @samples TABLE (Service nvarchar(100), Student nvarchar(20), Message nvarchar(1000),
    DaysAgo int, StartHour int, Minutes int, Status int, Stars int, Review nvarchar(1000));

-- Status: 0 = Pending, 1 = Accepted, 2 = Declined, 3 = Completed, 4 = Cancelled. Stars 0 = no review.
INSERT INTO @samples VALUES
    (N'Algebra & Pre-Calculus Coaching', N'juan', N'Can you help me with factoring? We have a long quiz next week.', 14, 17, 60, 3, 5, N'Ate Maria is very patient. I finally understand factoring!'),
    (N'Python & Intro Programming for Beginners', N'angelica', N'I want to learn the basics of Python for my thesis data.', 12, 14, 90, 3, 4, N'Clear examples. I just wish we had more time for exercises.'),
    (N'Basic Accounting: FAR Made Simple', N'paolo', N'I don''t understand adjusting entries at all, please help.', 15, 9, 120, 3, 5, N'He uses real-life examples so it''s easy to follow.'),
    (N'Peer Study Group: General Chemistry', N'bea', N'Can I join the stoichiometry session?', 7, 15, 120, 3, 3, N'Fun group, but we started late.'),
    (N'Algebra & Pre-Calculus Coaching', N'bea', N'I need help with trigonometric identities.', 9, 18, 60, 3, 0, N''),
    (N'Essay Writing & Grammar Clinic', N'juan', N'Can you check my essay about climate change?', 4, 16, 60, 3, 0, N''),
    (N'Algebra & Pre-Calculus Coaching', N'mark', N'Review for the college algebra midterms.', 6, 17, 60, 4, 0, N''),
    (N'Essay Writing & Grammar Clinic', N'paolo', N'Can you write my reaction paper for me?', 8, 16, 60, 2, 0, N''),
    (N'Python & Intro Programming for Beginners', N'mark', N'Can we go over lists and dictionaries?', 5, 15, 60, 0, 0, N''),
    (N'Basic Accounting: FAR Made Simple', N'bea', N'Help with journal entries please.', 10, 10, 60, 1, 0, N''),
    (N'Biology Reviewer for UPCAT & NMAT', N'angelica', N'Can we review cell division?', 1, 13, 90, 1, 0, N''),
    (N'Biology Reviewer for UPCAT & NMAT', N'juan', N'I''d like to review genetics for the UPCAT.', -4, 13, 60, 1, 0, N'');

INSERT INTO BookingRequests (TutorServiceId, StudentId, Message, SessionDate, DurationMinutes, Status, CreatedAt)
SELECT s.Id, u.Id, x.Message, d.Start, x.Minutes, x.Status,
    CASE WHEN x.DaysAgo > 0 THEN DATEADD(day, -3, d.Start) ELSE DATEADD(day, -1, GETDATE()) END
FROM @samples x
JOIN TutorServices s ON s.Title = x.Service AND s.IsHidden = 0
JOIN Users u ON u.Username = x.Student
CROSS APPLY (SELECT DATEADD(hour, x.StartHour, CAST(CAST(DATEADD(day, -x.DaysAgo, GETDATE()) AS date) AS datetime2)) AS Start) d
WHERE NOT EXISTS (SELECT 1 FROM BookingRequests b WHERE b.TutorServiceId = s.Id AND b.StudentId = u.Id AND b.Message = x.Message);

INSERT INTO Reviews (TutorServiceId, StudentId, Stars, Comment, CreatedAt)
SELECT s.Id, u.Id, x.Stars, x.Review, DATEADD(day, 1 - x.DaysAgo, GETDATE())
FROM @samples x
JOIN TutorServices s ON s.Title = x.Service AND s.IsHidden = 0
JOIN Users u ON u.Username = x.Student
WHERE x.Stars > 0
    AND NOT EXISTS (SELECT 1 FROM Reviews r WHERE r.TutorServiceId = s.Id AND r.StudentId = u.Id);

-- count the real numbers instead of the made up ones
UPDATE s SET
    SessionsDone = (SELECT COUNT(*) FROM BookingRequests b WHERE b.TutorServiceId = s.Id AND b.Status = 3),
    ReviewCount = (SELECT COUNT(*) FROM Reviews r WHERE r.TutorServiceId = s.Id),
    Rating = ISNULL((SELECT AVG(CAST(r.Stars AS float)) FROM Reviews r WHERE r.TutorServiceId = s.Id), 0)
FROM TutorServices s;

COMMIT;
