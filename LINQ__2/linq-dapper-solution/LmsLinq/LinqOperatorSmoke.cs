using LmsLinq.Data;
using LmsLinq.Models;

namespace LmsLinq;

public static class LinqOperatorSmoke
{
    public static void Run(LmsDb db)
    {
        var passed = 0;

        void Check(string name, bool condition)
        {
            if (!condition)
                throw new Exception($"Failed: {name}");

            Console.WriteLine($"OK {name}");
            passed++;
        }

        Console.WriteLine("=== LINQ operator readiness ===");

        Check("Where", db.StudentList.Where(s => s.CurrentGpa >= 3.5m).Any());
        Check("Where nullables", db.StudentList.Where(s => s.CurrentGpa == null).Any());
        Check("Take/Skip", db.CourseList.OrderBy(c => c.Code).Skip(10).Take(5).Count() == 5);
        Check("TakeWhile/SkipWhile",
            db.StudentList.OrderBy(s => s.StudentNumber).SkipWhile(s => s.CurrentGpa == null).TakeWhile(s => s.Id > 0).Any());

        Check("Select", db.UserList.Select(u => u.Email).Any());
        Check("SelectMany (enrollments per student via join)",
            db.StudentList.SelectMany(s => db.EnrollmentList.Where(e => e.StudentId == s.Id).Take(1)).Any());
        Check("SelectMany (enrollments via navigation)",
            db.StudentList.SelectMany(s => s.Enrollments.Take(1)).Any());
        Check("Navigation graph (Enrollment -> Section -> Course -> Department)",
            db.EnrollmentList.Select(e => e.Section.Course.Department.Name).Any());

        Check("Join",
            db.StudentList.Join(db.UserList, s => s.UserId, u => u.Id, (s, u) => u.Email).Any());
        Check("GroupJoin / DefaultIfEmpty (sections with/without enrollments)",
            db.SectionList
                .GroupJoin(db.EnrollmentList, s => s.Id, e => e.SectionId, (s, ens) => new { s, ens })
                .SelectMany(x => x.ens.DefaultIfEmpty(), (x, e) => new { x.s.SectionCode, HasEnrollment = e != null })
                .Any(x => !x.HasEnrollment));
        Check("Zip",
            db.DepartmentList.Zip(db.ProgramList, (d, p) => d.Code + "-" + p.Code).Any());

        Check("OrderBy/ThenBy",
            db.StudentList.OrderByDescending(s => s.CurrentGpa).ThenBy(s => s.StudentNumber).Take(3).Count() == 3);
        Check("Reverse", db.CourseList.OrderBy(c => c.Id).Reverse().First().Id == db.CourseList.Max(c => c.Id));

        Check("GroupBy", db.EnrollmentList.GroupBy(e => e.EnrollmentStatusId).Count() >= 3);
        Check("ToLookup", db.AssessmentsList.ToLookup(a => a.AssessmentTypeId).Count >= 3);

        Check("Count/Sum/Average/Min/Max",
            db.InvoiceList.Count > 0
            && db.InvoiceList.Sum(i => i.TotalAmount) > 0
            && db.InvoiceList.Average(i => i.TotalAmount) > 0
            && db.StudentList.Where(s => s.CurrentGpa != null).Min(s => s.CurrentGpa) <=
               db.StudentList.Where(s => s.CurrentGpa != null).Max(s => s.CurrentGpa));
        Check("Aggregate",
            db.DepartmentList.Select(d => d.Code).Aggregate((a, b) => a + "," + b).Contains(','));

        Check("Any/All/Contains",
            db.EnrollmentList.Any(e => e.EnrollmentStatusId == 4)
            && db.RoleList.Where(r => !r.IsDeleted).All(r => !string.IsNullOrWhiteSpace(r.Code))
            && db.AssessmentTypeList.Select(t => t.Code).Contains("QUIZ"));

        Check("First/FirstOrDefault/SingleOrDefault/Last/ElementAt",
            db.UserList.First().Id > 0
            && db.StudentList.FirstOrDefault(s => s.CurrentGpa == null) != null
            && db.RoleList.SingleOrDefault(r => r.Code == "admin") != null
            && db.CourseList.Last().Id > 0
            && db.DepartmentList.ElementAt(0).Id > 0);

        var namesA = db.UserList.Select(u => u.FirstName + " " + u.LastName).Take(200).ToList();
        var namesB = db.UserList.Select(u => u.FirstName + " " + u.LastName).Skip(100).Take(200).ToList();
        var omarHassan = db.UserList.Count(u => u.FirstName == "Omar" && u.LastName == "Hassan");
        Check("Distinct/Union/Intersect/Except",
            omarHassan >= 2
            && namesA.Distinct().Count() < namesA.Count
            && namesA.Union(namesB).Any()
            && namesA.Intersect(namesB).Any()
            && namesA.Except(namesB).Any());

        Check("ToList/ToArray/ToDictionary/Cast",
            db.PaymentMethodList.ToList().Count > 0
            && db.PaymentMethodList.ToArray().Length > 0
            && db.AssessmentTypeList.ToDictionary(t => t.Id, t => t.Code).ContainsKey(1)
            && db.AssessmentTypeList.Cast<object>().Any());

        Check("Concat/Append/Prepend",
            db.RoleList.Where(r => !r.IsDeleted).Concat(db.RoleList.Where(r => r.IsDeleted)).Count()
                == db.RoleList.Count
            && db.DepartmentList.Select(d => d.Code).Append("XX").Prepend("00").Count()
                == db.DepartmentList.Count + 2);

        Check("Chunk", db.StudentList.Chunk(100).Any(c => c.Length > 0));

        Check("Inactive courses", db.CourseList.Any(c => !c.IsActive));
        Check("Unpublished assessments", db.AssessmentsList.Any(a => !a.IsPublished));
        Check("In-progress attempts (null score)", db.AssessmentAttemptList.Any(a => a.Score == null));
        Check("Empty sections",
            db.SectionList.Any(s => !db.EnrollmentList.Any(e => e.SectionId == s.Id)));
        Check("Students without enrollments",
            db.StudentList.Any(s => !db.EnrollmentList.Any(e => e.StudentId == s.Id)));

        Check("Nav required: Enrollment -> Section -> Course -> Department + Student.User",
            !db.EnrollmentList.Any(e =>
                e.Section is null || e.Student is null || e.EnrollmentStatus is null
                || e.ProgramMembership is null || e.Section.Course is null
                || e.Section.Course.Department is null || e.Student.User is null));
        Check("Nav required: Section/Course/Term, Invoice/Payment, Attendance, Attempts/Answers",
            !db.SectionList.Any(s => s.Course is null || s.Term is null)
            && !db.InvoiceList.Any(i => i.Student is null || i.Term is null || i.Student.User is null)
            && !db.PaymentList.Any(p => p.Invoice is null || p.PaymentMethod is null || p.CreatedByUser is null)
            && !db.AttendanceRecordList.Any(r =>
                r.AttendanceSession is null || r.Enrollment is null
                || r.AttendanceStatus is null || r.RecordedByUser is null)
            && !db.AssessmentAttemptList.Any(a => a.Assessment is null || a.Enrollment is null)
            && !db.AttemptAnswerList.Any(a => a.AssessmentAttempt is null || a.Question is null)
            && !db.QuestionList.Any(q => q.Course is null || q.CreatedByUser is null));
        Check("Nav optional FK consistency (Section?/GradedBy?/SelectedChoice?)",
            !db.AnnouncementList.Any(a =>
                a.CreatedByUser is null
                || (a.SectionId != null && a.Section is null)
                || (a.SectionId == null && a.Section != null))
            && !db.AssessmentAttemptList.Any(a => a.GradedByUserId != null && a.GradedByUser is null)
            && !db.AttemptAnswerList.Any(a => a.SelectedChoiceId != null && a.SelectedChoice is null));
        Check("Nav collections populated (and some intentionally empty)",
            db.StudentList.Count(s => s.Enrollments.Count > 0) > 1000
            && db.StudentList.Any(s => s.Enrollments.Count == 0)
            && db.SectionList.Any(s => s.Enrollments.Count == 0)
            && db.CourseList.Any(c => c.Sections.Count > 0)
            && db.AssessmentsList.Any(a => a.Attempts.Count > 0));

        Console.WriteLine($"=== {passed} checks passed — dataset ready for LINQ operator quizzes ===");
    }
}