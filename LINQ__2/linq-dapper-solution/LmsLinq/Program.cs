
using LmsLinq.Data;

var db = LmsDb.CreateSeeded(seed: 42);
const string CurrentTerm = "2026-SPRING";


var q01 = db.CourseList
    .Where(course => course.Department.Code == "AI" && course.IsActive && course.CreditHours >= 3
                     && course.Modules.Any(module => module.IsPublished))
    .Select(course => new
    {
        course.Code, course.Title, course.CreditHours,
        Published = course.Modules.Count(module => module.IsPublished)
    })
    .OrderByDescending(row => row.CreditHours)
    .ThenBy(row => row.Title);
Console.WriteLine("\nQ01");
foreach (var row in q01)
    Console.WriteLine($"{row.Code} | {row.Title} | {row.CreditHours:0.##} | {row.Published}");


var q02 = db.SectionList
    .Where(section => section.Term.TermCode == CurrentTerm && section.Course.Department.Code == "CS")
    .SelectMany(section => section.Instructors,
        (section, assignment) => new { assignment.Instructor, section.CourseId })
    .GroupBy(pair => pair.Instructor)
    .Select(group => new
    {
        Name = $"{group.Key.User.FirstName} {group.Key.User.LastName}",
        group.Key.AcademicTitle,
        Sections = group.Count(),
        Courses = group.Select(pair => pair.CourseId).Distinct().Count()
    })
    .OrderByDescending(row => row.Sections)
    .ThenBy(row => row.Name);
Console.WriteLine("\nQ02");
foreach (var row in q02)
    Console.WriteLine($"{row.Name} | {row.AcademicTitle} | {row.Sections} | {row.Courses}");


var q03 = db.EnrollmentList
    .Where(enrollment => enrollment.FinalScore.HasValue)
    .GroupBy(enrollment => new
    {
        enrollment.Section.Term.TermCode,
        enrollment.Section.Term.StartDate,
        Department = enrollment.Section.Course.Department.Code
    })
    .Where(group => group.Count() >= 50)
    .Select(group => new
    {
        group.Key.TermCode, group.Key.StartDate, group.Key.Department,
        Graded = group.Count(),
        Average = group.Average(enrollment => enrollment.FinalScore!.Value)
    })
    .OrderBy(row => row.StartDate)
    .ThenByDescending(row => row.Average);
Console.WriteLine("\nQ03");
foreach (var row in q03)
    Console.WriteLine($"{row.TermCode} | {row.Department} | {row.Graded} | {row.Average:F2}");


var studentsById = db.StudentList.ToDictionary(student => student.Id);
var q04 = db.InvoiceList
    .AggregateBy(
        invoice => invoice.StudentId,
        (Invoices: 0, Owed: 0m),
        (total, invoice) => (total.Invoices + 1, total.Owed + invoice.TotalAmount - invoice.PaidAmount))
    .Where(pair => pair.Value.Owed > 15_000m)
    .Select(pair => new { Student = studentsById[pair.Key], pair.Value.Invoices, pair.Value.Owed })
    .OrderByDescending(row => row.Owed)
    .ThenBy(row => row.Student.StudentNumber);
Console.WriteLine("\nQ04");
foreach (var row in q04)
    Console.WriteLine($"{row.Student.StudentNumber} | {row.Student.User.FirstName} {row.Student.User.LastName} | {row.Invoices} | {row.Owed:N0}");


var q05 = db.AcademicTermList
    .LeftJoin(db.InvoiceList,
        term => term.Id,
        invoice => invoice.TermId,
        (term, invoice) => new { term, invoice })
    .GroupBy(pair => pair.term)
    .OrderBy(group => group.Key.StartDate)
    .Select(group => new
    {
        group.Key.TermCode,
        Invoices = group.Count(pair => pair.invoice != null),
        Billed = group.Sum(pair => pair.invoice?.TotalAmount ?? 0m),
        Collected = group.Sum(pair => pair.invoice?.PaidAmount ?? 0m)
    });
Console.WriteLine("\nQ05");
foreach (var row in q05)
    Console.WriteLine($"{row.TermCode} | {row.Invoices} | {row.Billed:N0} | {row.Collected:N0}");


var q06 = db.EnrollmentList
    .Where(enrollment => enrollment.EnrollmentStatus.Code == "FAILED")
    .SelectMany(
        failed => failed.Student.Enrollments.Where(later =>
            later.Section.CourseId == failed.Section.CourseId
            && later.Section.Term.StartDate > failed.Section.Term.StartDate
            && later.EnrollmentStatus.Code == "COMPLETED"),
        (failed, passed) => new
        {
            failed.Student.StudentNumber,
            CourseCode = failed.Section.Course.Code,
            FailedIn = failed.Section.Term.TermCode,
            PassedIn = passed.Section.Term.TermCode,
            passed.FinalScore
        })
    .OrderBy(row => row.StudentNumber)
    .ThenBy(row => row.CourseCode)
    .ThenBy(row => row.PassedIn)
    .DistinctBy(row => (row.StudentNumber, row.CourseCode));
Console.WriteLine("\nQ06");
foreach (var row in q06)
    Console.WriteLine($"{row.StudentNumber} | {row.CourseCode} | {row.FailedIn} | {row.PassedIn} | {row.FinalScore:0.00}");

var q07Student = db.StudentList.Single(student => student.StudentNumber == "S202000001");
var q07Program = q07Student.Memberships.Single(membership => membership.IsActive).Program;
var q07Completed = q07Student.Enrollments
    .Where(enrollment => enrollment.EnrollmentStatus.Code == "COMPLETED")
    .Select(enrollment => enrollment.Section.CourseId);
var q07 = q07Program.ProgramCourses
    .Where(programCourse => programCourse.IsRequired)
    .ExceptBy(q07Completed, programCourse => programCourse.CourseId)
    .OrderBy(programCourse => programCourse.RecommendedTerm)
    .ThenBy(programCourse => programCourse.Course.Code);
Console.WriteLine("\nQ07");
foreach (var row in q07)
    Console.WriteLine($"{row.RecommendedTerm} | {row.Course.Code} | {row.Course.Title}");


var q08Section = db.SectionList
    .Where(section => section.Term.TermCode == CurrentTerm)
    .MaxBy(section => section.Enrollments.Count)!;
var q08Instructors = q08Section.Instructors
    .Select(assignment => new { Role = "Instructor", assignment.Instructor.User.Email })
    .OrderBy(person => person.Email);
var q08Students = q08Section.Enrollments
    .Where(enrollment => enrollment.EnrollmentStatus.Code == "ENROLLED")
    .Select(enrollment => new { Role = "Student", enrollment.Student.User.Email })
    .OrderBy(person => person.Email);
var q08 = q08Instructors.UnionBy(q08Students, person => person.Email);
Console.WriteLine("\nQ08");
foreach (var row in q08)
    Console.WriteLine($"{q08Section.SectionCode} | {row.Role} | {row.Email}");


var q09History = db.EnrollmentList
    .ToLookup(enrollment => (enrollment.StudentId, enrollment.Section.CourseId));
var q09 = db.EnrollmentList
    .Where(enrollment => enrollment.Section.Term.TermCode == CurrentTerm
                         && enrollment.EnrollmentStatus.Code == "ENROLLED"
                         && enrollment.Section.Course.Department.Code == "CS")
    .SelectMany(
        enrollment => enrollment.Section.Course.Prerequisites.Where(prerequisite =>
            !q09History[(enrollment.StudentId, prerequisite.PrerequisiteCourseId)]
                .Any(past => past.EnrollmentStatus.Code == "COMPLETED"
                             && past.FinalScore >= prerequisite.MinimumGradePercent)),
        (enrollment, prerequisite) => new
        {
            enrollment.Student.StudentNumber,
            Course = enrollment.Section.Course.Code,
            Missing = prerequisite.PrerequisiteCourse.Code,
            prerequisite.MinimumGradePercent
        })
    .OrderBy(row => row.Course)
    .ThenBy(row => row.StudentNumber);
Console.WriteLine("\nQ09");
foreach (var row in q09)
    Console.WriteLine($"{row.StudentNumber} | {row.Course} | {row.Missing} | {row.MinimumGradePercent:0.##}");


var q10Sections = db.SectionList
    .Where(section => section.Term.TermCode == CurrentTerm)
    .ToDictionary(section => section.Id);
var q10 = db.EnrollmentList
    .Where(enrollment => q10Sections.ContainsKey(enrollment.SectionId)
                         && enrollment.EnrollmentStatus.CountsTowardCapacity)
    .CountBy(enrollment => enrollment.SectionId)
    .Select(pair => new { Section = q10Sections[pair.Key], Enrolled = pair.Value })
    .Where(row => row.Enrolled > row.Section.Capacity)
    .OrderByDescending(row => row.Enrolled - row.Section.Capacity)
    .ThenBy(row => row.Section.SectionCode);
Console.WriteLine("\nQ10");
foreach (var row in q10)
    Console.WriteLine($"{row.Section.SectionCode} | {row.Section.Course.Code} | {row.Section.Capacity} | {row.Enrolled} | {row.Enrolled - row.Section.Capacity}");


var q11Grades = db.EnrollmentList
    .Where(enrollment => enrollment.Section.Term.TermCode == "2025-SPRING"
                         && enrollment.Section.Course.Department.Code == "CS"
                         && enrollment.FinalGrade != null)
    .ToList();
var q11 = q11Grades
    .CountBy(enrollment => enrollment.FinalGrade!)
    .OrderBy(pair => pair.Key, StringComparer.Ordinal);
Console.WriteLine("\nQ11");
foreach (var pair in q11)
    Console.WriteLine($"{pair.Key} | {pair.Value} | {pair.Value * 100.0 / q11Grades.Count:F1}%");


var q12 = db.ProgramList
    .Where(program => program.IsActive && !program.IsDeleted)
    .OrderBy(program => program.Code)
    .Select(program => new
    {
        program.Code,
        Path = program.ProgramCourses
            .Where(programCourse => programCourse.IsRequired)
            .OrderBy(programCourse => programCourse.RecommendedTerm)
            .ThenBy(programCourse => programCourse.Course.Code)
            .Take(5)
            .Select(programCourse => programCourse.Course.Code)
            .Aggregate("", (line, code) => line.Length == 0 ? code : $"{line} → {code}")
    });
Console.WriteLine("\nQ12");
foreach (var row in q12)
    Console.WriteLine($"{row.Code} | {row.Path}");


var q13 = db.SectionList
    .Where(section => section.Term.TermCode == CurrentTerm && section.Course.Department.Code == "CS")
    .Select(section => new
    {
        section.SectionCode,
        CourseCode = section.Course.Code,
        Students = section.Enrollments.Count
    })
    .OrderBy(row => row.SectionCode)
    .GroupBy(row => row.CourseCode)
    .Where(group => group.Count() > 1)
    .OrderBy(group => group.Key)
    .Select(group => new
    {
        CourseCode = group.Key,
        Busiest = group.MaxBy(row => row.Students)!,
        Quietest = group.MinBy(row => row.Students)!
    });
Console.WriteLine("\nQ13");
foreach (var row in q13)
    Console.WriteLine($"{row.CourseCode} | {row.Busiest.SectionCode} | {row.Busiest.Students} | {row.Quietest.SectionCode} | {row.Quietest.Students}");


var q14 = db.EnrollmentList
    .Where(enrollment => enrollment.Section.Course.Code == "CS101"
                         && enrollment.Section.Term.TermCode == CurrentTerm
                         && enrollment.EnrollmentStatus.Code == "ENROLLED")
    .Select(enrollment => enrollment.Student)
    .OrderBy(student => student.User.LastName)
    .ThenBy(student => student.User.FirstName)
    .Chunk(40)
    .Select((hall, index) => new
    {
        Hall = index + 1,
        Seats = hall.Length,
        First = hall[0].StudentNumber,
        Last = hall[^1].StudentNumber
    });
Console.WriteLine("\nQ14");
foreach (var row in q14)
    Console.WriteLine($"Hall {row.Hall} | {row.Seats} | {row.First} | {row.Last}");


var q15Board = db.StudentList
    .Where(student => student.CurrentGpa.HasValue)
    .OrderByDescending(student => student.CurrentGpa)
    .ThenBy(student => student.StudentNumber)
    .Index()
    .ToList();
var q15Page = q15Board.Skip(2 * 10).Take(10);
var q15Rank100 = q15Board.ElementAtOrDefault(99);
Console.WriteLine("\nQ15");
foreach (var row in q15Page.Append(q15Rank100).Where(row => row.Item != null))
    Console.WriteLine($"{row.Index + 1} | {row.Item.StudentNumber} | {row.Item.User.FirstName} {row.Item.User.LastName} | {row.Item.CurrentGpa:F2}");


var q16Course = db.EnrollmentList
    .Where(enrollment => enrollment.FinalScore.HasValue)
    .CountBy(enrollment => enrollment.Section.Course)
    .MaxBy(pair => pair.Value)
    .Key;
var q16Terms = db.EnrollmentList
    .Where(enrollment => enrollment.FinalScore.HasValue && enrollment.Section.CourseId == q16Course.Id)
    .GroupBy(enrollment => enrollment.Section.Term)
    .OrderBy(group => group.Key.StartDate)
    .Select(group => new
    {
        group.Key.TermCode,
        Average = group.Average(enrollment => enrollment.FinalScore!.Value)
    })
    .ToList();
var q16Last4 = q16Terms.TakeLast(4).ToList();
var q16 = q16Last4.Skip(1)
    .Zip(q16Last4, (current, before) => new
    {
        current.TermCode, current.Average, Change = current.Average - before.Average
    });
Console.WriteLine("\nQ16");
foreach (var row in q16)
    Console.WriteLine($"{q16Course.Code} | {row.TermCode} | {row.Average:F2} | {row.Change:+0.00;-0.00;0.00}");


var q17WalletStudents = db.PaymentList
    .Where(payment => payment.PaymentMethod.Code == "WALLET")
    .Select(payment => payment.Invoice.StudentId)
    .ToHashSet();
var q17 = db.InvoiceList
    .Where(invoice => q17WalletStudents.Contains(invoice.StudentId) && invoice.TotalAmount > invoice.PaidAmount)
    .GroupBy(invoice => invoice.Student)
    .Select(group => new
    {
        group.Key.StudentNumber,
        Name = $"{group.Key.User.FirstName} {group.Key.User.LastName}",
        Open = group.Count(),
        Remaining = group.Sum(invoice => invoice.TotalAmount - invoice.PaidAmount)
    })
    .OrderByDescending(row => row.Remaining)
    .ThenBy(row => row.StudentNumber);
Console.WriteLine("\nQ17");
foreach (var row in q17)
    Console.WriteLine($"{row.StudentNumber} | {row.Name} | {row.Open} | {row.Remaining:N0}");


var q18 = db.EnrollmentList
    .OrderByDescending(enrollment => enrollment.EnrolledAtUtc)
    .ThenByDescending(enrollment => enrollment.Id)
    .DistinctBy(enrollment => enrollment.StudentId)
    .Where(enrollment => enrollment.EnrollmentStatus.Code is "DROPPED" or "WITHDRAWN")
    .OrderBy(enrollment => enrollment.Student.StudentNumber);
Console.WriteLine("\nQ18");
foreach (var row in q18)
    Console.WriteLine($"{row.Student.StudentNumber} | {row.Section.Course.Code} | {row.EnrollmentStatus.Name} | {row.EnrolledAtUtc:yyyy-MM-dd}");


var q19MultipleChoice = db.QuestionList
    .Where(question => question.Choices.Count > 0)
    .ToDictionary(question => question.Id);
var q19 = db.AttemptAnswerList
    .Where(answer => answer.SelectedChoiceId.HasValue && q19MultipleChoice.ContainsKey(answer.QuestionId))
    .GroupBy(answer => answer.QuestionId)
    .Where(group => group.Count() >= 50)
    .Select(group => new
    {
        Question = q19MultipleChoice[group.Key],
        Answers = group.Count(),
        CorrectPercent = group.Count(answer => answer.SelectedChoice!.IsCorrect) * 100.0 / group.Count()
    })
    .OrderBy(row => row.CorrectPercent)
    .ThenBy(row => row.Question.Id)
    .Take(10);
Console.WriteLine("\nQ19");
foreach (var row in q19)
    Console.WriteLine($"{row.Question.Id} | {row.Question.Prompt[..Math.Min(30, row.Question.Prompt.Length)]} | {row.Answers} | {row.CorrectPercent:F1}%");


var q20 = db.ProgramMembershipList
    .Where(membership => membership.IsActive)
    .Select(membership => new
    {
        membership.Program,
        membership.Student,
        FirstTerm = membership.Program.ProgramCourses
            .Where(programCourse => programCourse.IsRequired && programCourse.RecommendedTerm == 1)
            .ToList()
    })
    .Where(row => row.FirstTerm.Count > 0 && row.FirstTerm.All(programCourse =>
        row.Student.Enrollments.Any(enrollment =>
            enrollment.Section.CourseId == programCourse.CourseId
            && enrollment.EnrollmentStatus.Code == "COMPLETED"
            && enrollment.FinalScore >= programCourse.Course.PassingScore)))
    .OrderBy(row => row.Program.Code)
    .ThenBy(row => row.Student.StudentNumber);
Console.WriteLine("\nQ20");
foreach (var row in q20)
    Console.WriteLine($"{row.Program.Code} | {row.Student.StudentNumber} | {row.Student.User.FirstName} {row.Student.User.LastName} | {row.FirstTerm.Count}");
