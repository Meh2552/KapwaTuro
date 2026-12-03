using KapwaTuro.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace KapwaTuro.Data;

// Creates the database and adds sample data if it's empty.
// All the sample accounts use the password "password123".
public static class DbSeeder
{
    public const string DemoPassword = "password123";

    public static async Task SeedAsync(AppDbContext db)
    {
        // makes the database and tables from the classes in Entities.cs (only if the database doesn't exist yet)
        await db.Database.EnsureCreatedAsync();

        var hasher = new PasswordHasher<User>();

        // make sure there is always an admin account
        if (!await db.Users.AnyAsync(u => u.Role == Roles.Admin))
        {
            var admin = new User
            {
                Username = "admin",
                Name = "Kapwa Admin",
                School = "KapwaTuro Team",
                Role = Roles.Admin,
                JoinedAt = DateTime.Now
            };
            admin.PasswordHash = hasher.HashPassword(admin, DemoPassword);
            db.Users.Add(admin);
            await db.SaveChangesAsync();
        }

        if (await db.Questions.AnyAsync())
            return; // already has data

        // ---- Users ----
        User AddUser(string username, string name, string school, int points, int daysAgo, bool moderator = false)
        {
            var u = new User
            {
                Username = username,
                Name = name,
                School = school,
                Points = points,
                Role = moderator ? Roles.Moderator : Roles.Student,
                JoinedAt = DateTime.Now.AddDays(-daysAgo)
            };
            u.PasswordHash = hasher.HashPassword(u, DemoPassword);
            db.Users.Add(u);
            return u;
        }

        AddUser("moderator", "Kapwa Moderator", "KapwaTuro Team", 0, 240, moderator: true);
        var maria = AddUser("maria", "Maria Santos", "UP Diliman", 420, 210, moderator: true);
        var angelica = AddUser("angelica", "Angelica Reyes", "Ateneo de Manila University", 310, 180);
        var paolo = AddUser("paolo", "Paolo Garcia", "Mapúa University", 265, 150);
        var bea = AddUser("bea", "Bea Mendoza", "University of Santo Tomas", 190, 120);
        var mark = AddUser("mark", "Mark Villanueva", "De La Salle University", 130, 90);
        var juan = AddUser("juan", "Juan Dela Cruz", "Polytechnic University of the Philippines", 85, 30);

        // ---- Questions, answers, votes ----
        Question Q(string title, string body, string subject, string grade, User author, double hoursAgo, int views)
        {
            var q = new Question
            {
                Title = title, Body = body, Subject = subject, GradeLevel = grade,
                Author = author, Views = views, CreatedAt = DateTime.Now.AddHours(-hoursAgo)
            };
            db.Questions.Add(q);
            return q;
        }

        Answer A(Question q, User author, string body, double hoursAgo, bool best = false, params User[] voters)
        {
            var a = new Answer { Author = author, Body = body, CreatedAt = DateTime.Now.AddHours(-hoursAgo), IsBest = best };
            foreach (var v in voters) a.Votes.Add(new AnswerVote { User = v });
            q.Answers.Add(a);
            return a;
        }

        Comment C(Question q, User author, string body, double hoursAgo, Answer? answer = null, Comment? parent = null)
        {
            var c = new Comment { Question = q, Answer = answer, Parent = parent, Author = author, Body = body, CreatedAt = DateTime.Now.AddHours(-hoursAgo) };
            db.Comments.Add(c);
            return c;
        }

        var q1 = Q("How do I solve quadratic equations using the quadratic formula?",
            "Our teacher showed us x = (-b ± √(b² - 4ac)) / 2a but I keep getting the wrong answers.\n\nFor example: 2x² + 3x - 2 = 0. Can someone walk me through it step by step?",
            "Mathematics", "Junior High (7–10)", juan, 30, 142);
        var a1 = A(q1, maria,
            "Sure! First, identify a, b and c from ax² + bx + c = 0:\n  a = 2, b = 3, c = -2\n\n1) Compute the discriminant: b² - 4ac = 9 - 4(2)(-2) = 9 + 16 = 25\n2) Take the square root: √25 = 5\n3) Plug in: x = (-3 ± 5) / (2·2) = (-3 ± 5) / 4\n\nSo x = 2/4 = 1/2, or x = -8/4 = -2.\n\nCommon mistake: forgetting that c is negative, so -4ac becomes +16. Always write the signs in parentheses!",
            24, true, juan, angelica, paolo, bea, mark);
        A(q1, mark,
            "You can also check your answer by factoring: 2x² + 3x - 2 = (2x - 1)(x + 2). Setting each factor to zero gives x = 1/2 and x = -2, same as the formula.",
            26, false, juan, angelica);
        var c1 = C(q1, juan, "Thank you!! I was forgetting the negative sign on c the whole time 😅", 23, a1);
        var c2 = C(q1, maria, "Happens to everyone! Try writing (-2) with parentheses every time.", 22, a1, c1);
        C(q1, juan, "Will do, salamat po!", 21, a1, c2);
        C(q1, bea, "Is the quadratic formula always better than factoring?", 20);

        var q2 = Q("What's the difference between mitosis and meiosis?",
            "I always mix them up during quizzes. Is there an easy way to remember which one makes sex cells?",
            "Biology", "Senior High (11–12)", bea, 50, 98);
        A(q2, angelica,
            "Quick trick: think \"MEiosis = ME + my partner\" — it makes gametes (sex cells) for reproduction.\n\n• Mitosis: 1 division → 2 identical diploid (2n) body cells. Used for growth and repair.\n• Meiosis: 2 divisions → 4 genetically different haploid (n) cells. Used to make eggs and sperm.\n\nAlso, crossing over happens only in meiosis (Prophase I), which is why the cells are genetically unique.",
            46, false, bea, maria, juan);

        var q3 = Q("Paano isulat ang isang mahusay na sanaysay?",
            "May sanaysay kami sa Filipino tungkol sa \"Kahalagahan ng Wika.\" Ano ang tamang balangkas at paano gawing kawili-wili ang simula?",
            "Filipino", "Senior High (11–12)", paolo, 70, 64);
        A(q3, bea,
            "Gamitin ang tatlong bahagi:\n\n1) Panimula — magsimula sa isang tanong, kasabihan, o maikling kuwento para makuha ang atensyon ng mambabasa. Ilagay ang iyong pangunahing ideya (thesis).\n2) Katawan — 2 hanggang 3 talata, bawat isa may isang punto at halimbawa.\n3) Wakas — ibuod ang mga punto at mag-iwan ng hamon o repleksyon.\n\nHalimbawa ng simula: \"Kung mawawala bukas ang ating wika, paano natin sasabihin sa ating mga magulang na mahal natin sila?\"",
            60, false, paolo, angelica);

        var q4 = Q("Why does my Python for-loop skip elements when I remove items from a list?",
            "I'm trying to remove all even numbers:\n\nnums = [2, 4, 5, 6, 7]\nfor n in nums:\n    if n % 2 == 0:\n        nums.remove(n)\nprint(nums)\n\nI expected [5, 7] but got [4, 5, 7]. What's happening?",
            "Computer Science", "College", angelica, 20, 121);
        var a4 = A(q4, paolo,
            "You're changing the list while looping over it. When you remove 2, everything shifts left, so 4 moves into index 0 — but the loop has already moved on to index 1, so 4 gets skipped.\n\nFix: build a new list instead:\n\nnums = [n for n in nums if n % 2 != 0]\n\nor loop over a copy: for n in nums[:]:",
            18, true, angelica, maria, juan, mark);
        C(q4, mark, "The list comprehension version is also faster. Nice one!", 16, a4);

        Q("How do I compute depreciation using the straight-line method?",
            "A machine costs ₱500,000, has a salvage value of ₱50,000 and a useful life of 5 years. How do I compute the annual depreciation and the book value after 3 years?",
            "Accounting", "College", mark, 6, 23);

        var q6 = Q("What were the main causes of the 1896 Philippine Revolution?",
            "Our Araling Panlipunan report is about the Katipunan. What are the main causes I should include?",
            "Araling Panlipunan", "Junior High (7–10)", juan, 90, 77);
        A(q6, maria,
            "Key causes you can group into three:\n\n1) Political — abuses of Spanish officials and friars, no representation in the Spanish Cortes.\n2) Economic — forced labor (polo y servicio), heavy taxes, and land grabbing by friar estates.\n3) Ideological — the execution of GomBurZa (1872) and the writings of the Propagandists (Rizal's Noli and Fili) awakened nationalism.\n\nThe immediate trigger was the discovery of the Katipunan in August 1896, which led to the Cry of Pugad Lawin.",
            80, false, juan, bea, paolo);

        var q7 = Q("Newton's second law — why is it F = ma and not F = mv?",
            "If something is moving fast it hits harder, so why doesn't force depend on velocity? I'm confused about the difference between force and momentum.",
            "Physics", "Senior High (11–12)", bea, 3, 18);
        C(q7, paolo, "Good question! Hint: look up impulse (F·t = change in momentum).", 2);

        var q8 = Q("When do I use \"who\" vs \"whom\"?",
            "Is it \"Who did you invite?\" or \"Whom did you invite?\" I always get confused.",
            "English", "Junior High (7–10)", paolo, 110, 54);
        A(q8, angelica,
            "Use the he/him test. Answer the question in your head:\n\n• \"You invited him.\" → him = whom → \"Whom did you invite?\"\n• \"He invited you.\" → he = who → \"Who invited you?\"\n\nIn casual speech, \"who\" is fine for both, but use \"whom\" in formal essays.",
            100, false, paolo, juan);

        Q("How do I balance redox reactions in acidic solution?",
            "Example: MnO₄⁻ + Fe²⁺ → Mn²⁺ + Fe³⁺. I don't understand where the H⁺ and H₂O come from.",
            "Chemistry", "Senior High (11–12)", mark, 1.5, 9);

        // ---- Tutoring ----
        TutorService S(User tutor, string title, string desc, string subject, decimal rate, string mode,
            string availability, int daysAgo)
        {
            var s = new TutorService
            {
                Tutor = tutor, Title = title, Description = desc, Subject = subject, Rate = rate, Mode = mode,
                Availability = availability,
                CreatedAt = DateTime.Now.AddDays(-daysAgo)
            };
            db.TutorServices.Add(s);
            return s;
        }

        var algebra = S(maria, "Algebra & Pre-Calculus Coaching",
            "Struggling with equations, functions, or trigonometry? I break down every topic into small, easy steps and give you practice problems after each session.\n\nGood for Grade 9–12 students and college freshmen taking College Algebra. I also help with exam reviews (periodical tests, UPCAT math).",
            "Mathematics", 150, "Online", "Mon–Fri, 6:00–9:00 PM", 60);
        var python = S(paolo, "Python & Intro Programming for Beginners",
            "Learn programming from zero: variables, loops, functions, lists, and simple projects. We'll code together live so you can ask questions anytime.\n\nI can also help debug your school machine problems (MPs) — but I won't write them for you!",
            "Computer Science", 200, "Hybrid", "Sat–Sun, 1:00–6:00 PM", 40);
        var essay = S(angelica, "Essay Writing & Grammar Clinic",
            "Free peer tutoring for anyone who wants to write better essays in English. Bring your draft and we'll work on structure, grammar, and making your ideas clear.",
            "English", 0, "Online", "Tue & Thu, 4:00–6:00 PM", 35);
        var accounting = S(mark, "Basic Accounting: FAR Made Simple",
            "Journal entries, adjusting entries, financial statements — explained with real-life examples. Perfect for ABM students and first-year accountancy majors.",
            "Accounting", 180, "In-person", "Sat, 9:00 AM–12:00 NN (Taft area)", 20);
        var biology = S(bea, "Biology Reviewer for UPCAT & NMAT",
            "Focused review sessions covering cell biology, genetics, and human anatomy, with mock exam questions and memory tricks.",
            "Biology", 120, "Online", "Sun, 1:00–5:00 PM", 25);
        var chemistry = S(juan, "Peer Study Group: General Chemistry",
            "Let's study together! A free weekly study group for Gen Chem — stoichiometry, gas laws, and solutions. Everyone's welcome, even if you're just starting.",
            "Chemistry", 0, "In-person", "Wed, 3:00–5:00 PM (PUP library)", 10);

        python.Requests.Add(new BookingRequest
        {
            Student = juan,
            Message = "Hi! I'm a first-year IT student and I'm having trouble with loops and functions. Can you help me before our midterms?",
            SessionDate = DateTime.Today.AddDays(3).AddHours(14), // 2 PM, 3 days from now
            CreatedAt = DateTime.Now.AddHours(-5)
        });

        // ---- Sample sessions ----
        // daysAgo can be negative for a session in the future. stars = 0 means no review.
        void AddSession(TutorService service, User student, string message, int daysAgo, int hour, int minutes,
            RequestStatus status, int stars = 0, string review = "")
        {
            DateTime date = DateTime.Today.AddDays(-daysAgo).AddHours(hour);
            service.Requests.Add(new BookingRequest
            {
                Student = student,
                Message = message,
                SessionDate = date,
                DurationMinutes = minutes,
                Status = status,
                CreatedAt = daysAgo > 0 ? date.AddDays(-3) : DateTime.Now.AddDays(-1)
            });

            if (status == RequestStatus.Completed)
                service.SessionsDone++;

            if (stars > 0)
            {
                service.Reviews.Add(new Review { Student = student, Stars = stars, Comment = review, CreatedAt = date.AddDays(1) });
                service.ReviewCount = service.Reviews.Count;
                service.Rating = service.Reviews.Average(r => r.Stars);
            }
        }

        // completed and reviewed
        AddSession(algebra, juan, "Can you help me with factoring? We have a long quiz next week.", 14, 17, 60, RequestStatus.Completed,
            5, "Ate Maria is very patient. I finally understand factoring!");
        AddSession(python, angelica, "I want to learn the basics of Python for my thesis data.", 12, 14, 90, RequestStatus.Completed,
            4, "Clear examples. I just wish we had more time for exercises.");
        AddSession(accounting, paolo, "I don't understand adjusting entries at all, please help.", 15, 9, 120, RequestStatus.Completed,
            5, "He uses real-life examples so it's easy to follow.");
        AddSession(chemistry, bea, "Can I join the stoichiometry session?", 7, 15, 120, RequestStatus.Completed,
            3, "Fun group, but we started late.");
        // completed but not reviewed yet
        AddSession(algebra, bea, "I need help with trigonometric identities.", 9, 18, 60, RequestStatus.Completed);
        AddSession(essay, juan, "Can you check my essay about climate change?", 4, 16, 60, RequestStatus.Completed);
        // cancelled
        AddSession(algebra, mark, "Review for the college algebra midterms.", 6, 17, 60, RequestStatus.Cancelled);
        // declined
        AddSession(essay, paolo, "Can you write my reaction paper for me?", 8, 16, 60, RequestStatus.Declined);
        // expired: the tutor never answered
        AddSession(python, mark, "Can we go over lists and dictionaries?", 5, 15, 60, RequestStatus.Pending);
        // expired: accepted, but not marked within 7 days
        AddSession(accounting, bea, "Help with journal entries please.", 10, 10, 60, RequestStatus.Accepted);
        // ended yesterday, waiting for the tutor to mark it
        AddSession(biology, angelica, "Can we review cell division?", 1, 13, 90, RequestStatus.Accepted);
        // upcoming
        AddSession(biology, juan, "I'd like to review genetics for the UPCAT.", -4, 13, 60, RequestStatus.Accepted);

        // ---- Messages ----
        db.Messages.AddRange(
            new Message { Sender = juan, Recipient = maria, Body = "Hi Ate Maria! Thanks for the help with quadratic equations. Do you also teach factoring?", SentAt = DateTime.Now.AddHours(-20), ReadAt = DateTime.Now.AddHours(-19) },
            new Message { Sender = maria, Recipient = juan, Body = "Hi Juan! Yes, factoring is part of my Algebra sessions. You can book a slot on my tutoring page 😊", SentAt = DateTime.Now.AddHours(-19) },
            new Message { Sender = paolo, Recipient = juan, Body = "Saw your booking request. Saturday 2 PM works for me. Online or at the library?", SentAt = DateTime.Now.AddHours(-2) });

        await db.SaveChangesAsync();
    }
}
