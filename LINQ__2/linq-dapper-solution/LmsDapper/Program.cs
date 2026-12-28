using System.Diagnostics;
using System.Globalization;
using ClosedXML.Excel;
using Dapper;
using LmsDapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

var configuration = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json")
    .AddEnvironmentVariables()
    .Build();

string connectionString = configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Missing connection string.");

const byte TermOpen = 1;
const byte UserActive = 1;
const byte SectionOpen = 1;
const byte InvoicePaid = 3;
const byte PaymentKind = 1;
const byte PaymentCompleted = 2;

int currentTermId;
using (var connection = new SqlConnection(connectionString))
{
    currentTermId = await connection.QuerySingleAsync<int>(
        "SELECT TOP (1) Id FROM delivery.AcademicTerms WHERE Status = @Status ORDER BY StartDate DESC",
        new { Status = TermOpen });
}


Console.WriteLine("\n===== D01 =====");
await SearchCoursesAsync("CS", "data", 3m, page: 1);
await SearchCoursesAsync(null, null, null, page: 2);

async Task SearchCoursesAsync(string? departmentCode, string? titleWord, decimal? minHours, int page)
{
    using var connection = new SqlConnection(connectionString);

    var sql = """
        SELECT c.Code, c.Title, c.CreditHours, d.Name AS DepartmentName
        FROM academic.Courses c
        JOIN academic.Departments d ON d.Id = c.DepartmentId
        WHERE 1 = 1
        """;
    var parameters = new DynamicParameters();

    if (!string.IsNullOrWhiteSpace(departmentCode))
    {
        sql += " AND d.Code = @DepartmentCode";
        parameters.Add("DepartmentCode", departmentCode);
    }
    if (!string.IsNullOrWhiteSpace(titleWord))
    {
        sql += " AND c.Title LIKE @Title";
        parameters.Add("Title", $"%{titleWord}%");
    }
    if (minHours.HasValue)
    {
        sql += " AND c.CreditHours >= @MinHours";
        parameters.Add("MinHours", minHours.Value);
    }

    sql += " ORDER BY c.Title, c.Id OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY";
    parameters.Add("Skip", (page - 1) * 10);
    parameters.Add("Take", 10);

    var rows = await connection.QueryAsync<CourseRow>(sql, parameters);
    foreach (var row in rows)
        Console.WriteLine($"{page} | {row.Code} | {row.Title} | {row.CreditHours:0.##} | {row.DepartmentName}");
}


Console.WriteLine("\n===== D02 =====");
string existingEmail;
using (var connection = new SqlConnection(connectionString))
{
    existingEmail = await connection.QueryFirstAsync<string>(
        "SELECT TOP (1) Email FROM [identity].Users ORDER BY Id");
}
await LoginAsync(existingEmail);
await LoginAsync("ghost@simulation.academy");

async Task LoginAsync(string email)
{
    using var connection = new SqlConnection(connectionString);
    var user = await connection.QuerySingleOrDefaultAsync<LoginUser>(
        "SELECT Id, FirstName, Status FROM [identity].Users WHERE Email = @Email",
        new { Email = email });

    Console.WriteLine(user is null ? "wrong e-mail or password" : $"welcome {user.FirstName}");
}


Console.WriteLine("\n===== D03 =====");
using (var connection = new SqlConnection(connectionString))
{
    var existingId = await connection.QueryFirstOrDefaultAsync<int?>(
        "SELECT Id FROM academic.Courses WHERE Code = @Code",
        new { Code = "CS999" });

    if (existingId is not null)
    {
        Console.WriteLine($"CS999 already exists (Id {existingId})");
    }
    else
    {
        int newId = await connection.ExecuteScalarAsync<int>(
            """
            INSERT INTO academic.Courses
                (DepartmentId, Code, Title, CreditHours, PassingScore, IsActive, CreatedAtUtc)
            OUTPUT INSERTED.Id
            SELECT Id, @Code, @Title, @CreditHours, @PassingScore, 1, SYSUTCDATETIME()
            FROM academic.Departments
            WHERE Code = @DepartmentCode
            """,
            new { Code = "CS999", Title = "Cloud Security", CreditHours = 3m, PassingScore = 60m, DepartmentCode = "CS" });
        Console.WriteLine($"created CS999, Id {newId}");
    }

    int updated = await connection.ExecuteAsync(
        """
        UPDATE academic.Courses
        SET Title = @Title, CreditHours = @CreditHours
        WHERE Code = @Code AND (Title <> @Title OR CreditHours <> @CreditHours)
        """,
        new { Code = "CS999", Title = "Cloud Security Engineering", CreditHours = 4m });
    Console.WriteLine(updated == 0 ? "0 rows updated: already up to date" : $"{updated} row updated");

    var saved = await connection.QuerySingleAsync<(string Code, string Title, decimal CreditHours)>(
        "SELECT Code, Title, CreditHours FROM academic.Courses WHERE Code = @Code",
        new { Code = "CS999" });
    Console.WriteLine($"{saved.Code} | {saved.Title} | {saved.CreditHours:0.##} h");
}


Console.WriteLine("\n===== D04 =====");
using (var connection = new SqlConnection(connectionString))
{
    var dashboard = await connection.QuerySingleAsync<Dashboard>(
        """
        SELECT
            (SELECT COUNT(*)
             FROM [identity].StudentProfiles s
             JOIN [identity].Users u ON u.Id = s.UserId
             WHERE u.Status = @UserActive AND u.IsDeleted = 0)           AS ActiveStudents,
            (SELECT COUNT(*) FROM delivery.Sections
             WHERE TermId = @TermId AND Status = @SectionOpen)           AS OpenSections,
            (SELECT COUNT(*) FROM finance.Invoices
             WHERE PaidAmount < TotalAmount)                             AS UnpaidInvoices
        """,
        new { UserActive, SectionOpen, TermId = currentTermId });
    Console.WriteLine($"{dashboard.ActiveStudents} | {dashboard.OpenSections} | {dashboard.UnpaidInvoices}");
}


Console.WriteLine("\n===== D05 =====");
var watch = Stopwatch.StartNew();
using (var connection = new SqlConnection(connectionString))
{
    var sections = await connection.QueryAsync<Section>(
        "SELECT * FROM delivery.Sections WHERE TermId = @TermId",
        new { TermId = currentTermId });

    foreach (var section in sections)
    {
        var course = await connection.QueryFirstAsync<Course>(
            "SELECT * FROM academic.Courses WHERE Id = @Id",
            new { Id = section.CourseId });
        var students = await connection.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM delivery.Enrollments WHERE SectionId = @Id",
            new { Id = section.Id });
        Console.WriteLine($"{section.SectionCode} | {course.Code} | {course.Title} | {students}");
    }
}
watch.Stop();
long oldMs = watch.ElapsedMilliseconds;

watch.Restart();
using (var connection = new SqlConnection(connectionString))
{
    var rows = await connection.QueryAsync<SectionRow>(
        """
        SELECT s.SectionCode, c.Code AS CourseCode, c.Title AS CourseTitle,
               COUNT(e.Id) AS Students
        FROM delivery.Sections s
        JOIN academic.Courses c ON c.Id = s.CourseId
        LEFT JOIN delivery.Enrollments e ON e.SectionId = s.Id
        WHERE s.TermId = @TermId
        GROUP BY s.Id, s.SectionCode, c.Code, c.Title
        ORDER BY s.Id
        """,
        new { TermId = currentTermId });

    foreach (var row in rows)
        Console.WriteLine($"{row.SectionCode} | {row.CourseCode} | {row.CourseTitle} | {row.Students}");
}
watch.Stop();
Console.WriteLine($"old: took {oldMs} ms");
Console.WriteLine($"new: took {watch.ElapsedMilliseconds} ms");


Console.WriteLine("\n===== D06 =====");
using (var connection = new SqlConnection(connectionString))
{
    var sections = await connection.QueryAsync<Section, Course, Section>(
        """
        SELECT s.Id, s.CourseId, s.SectionCode,
               c.Id, c.Code, c.Title
        FROM delivery.Sections s
        JOIN academic.Courses c ON c.Id = s.CourseId
        WHERE s.TermId = @TermId
        ORDER BY s.SectionCode
        """,
        (section, course) =>
        {
            section.Course = course;
            return section;
        },
        new { TermId = currentTermId });

    foreach (var section in sections)
        Console.WriteLine($"{section.SectionCode} → {section.Course.Title}");
}


Console.WriteLine("\n===== D07 =====");
using (var connection = new SqlConnection(connectionString))
{
    var rows = await connection.QueryAsync<Invoice, StudentProfile, User, Invoice>(
        """
        SELECT TOP (10)
               i.Id, i.InvoiceNumber, i.TotalAmount, i.PaidAmount,
               s.StudentNumber,
               u.FirstName, u.LastName, u.Email
        FROM finance.Invoices i
        JOIN [identity].StudentProfiles s ON s.Id = i.StudentId
        JOIN [identity].Users u ON u.Id = s.UserId
        WHERE i.TermId = @TermId AND i.PaidAmount < i.TotalAmount
        ORDER BY i.TotalAmount - i.PaidAmount DESC, i.Id
        """,
        (invoice, student, user) =>
        {
            student.User = user;
            invoice.Student = student;
            return invoice;
        },
        new { TermId = currentTermId },
        splitOn: "StudentNumber,FirstName");

    foreach (var invoice in rows)
        Console.WriteLine($"{invoice.InvoiceNumber} | {invoice.Student.StudentNumber} | " +
                          $"{invoice.Student.User.FirstName} {invoice.Student.User.LastName} | " +
                          $"{invoice.Student.User.Email} | {invoice.TotalAmount - invoice.PaidAmount:N2}");
}


Console.WriteLine("\n===== D08 =====");
OpenInvoice? target;
using (var connection = new SqlConnection(connectionString))
{
    target = await connection.QueryFirstOrDefaultAsync<OpenInvoice>(
        """
        SELECT TOP (1) Id, TotalAmount - PaidAmount AS Remaining
        FROM finance.Invoices
        WHERE PaidAmount < TotalAmount
        ORDER BY IssuedAtUtc, Id
        """);
}

if (target is null)
{
    Console.WriteLine("no unpaid invoices");
}
else
{
    await PayAsync(500m);
    await PayAsync(await RemainingAsync(target.Id) + 1m);
    await PayAsync(0m);
    await PayAsync(await RemainingAsync(target.Id));
}

async Task<decimal> RemainingAsync(long invoiceId)
{
    using var connection = new SqlConnection(connectionString);
    return await connection.ExecuteScalarAsync<decimal>(
        "SELECT TotalAmount - PaidAmount FROM finance.Invoices WHERE Id = @Id",
        new { Id = invoiceId });
}

async Task PayAsync(decimal amount)
{
    if (amount <= 0)
    {
        Console.WriteLine("rejected: amount must be more than 0");
        return;
    }

    using var connection = new SqlConnection(connectionString);
    await connection.OpenAsync();

    var invoice = await connection.QueryFirstOrDefaultAsync<Invoice>(
        """
        SELECT TOP (1) Id, InvoiceNumber, TotalAmount, PaidAmount
        FROM finance.Invoices
        WHERE PaidAmount < TotalAmount
        ORDER BY IssuedAtUtc, Id
        """);
    if (invoice is null)
    {
        Console.WriteLine("no unpaid invoices");
        return;
    }

    using var transaction = connection.BeginTransaction();
    long paymentId = await connection.ExecuteScalarAsync<long>(
        """
        INSERT INTO finance.Payments
            (InvoiceId, PaymentMethodId, Amount, CurrencyCode, PaidAtUtc,
             CreatedByUserId, CreatedAtUtc, Kind, Status)
        OUTPUT INSERTED.Id
        SELECT i.Id, m.Id, @Amount, i.CurrencyCode, SYSUTCDATETIME(),
               s.UserId, SYSUTCDATETIME(), @Kind, @Status
        FROM finance.Invoices i
        JOIN [identity].StudentProfiles s ON s.Id = i.StudentId
        JOIN ref.PaymentMethods m ON m.Code = @MethodCode
        WHERE i.Id = @InvoiceId
        """,
        new { InvoiceId = invoice.Id, Amount = amount, Kind = PaymentKind, Status = PaymentCompleted, MethodCode = "CASH" },
        transaction);

    int updated = await connection.ExecuteAsync(
        """
        UPDATE finance.Invoices
        SET PaidAmount = PaidAmount + @Amount
        WHERE Id = @Id AND TotalAmount - PaidAmount >= @Amount
        """,
        new { invoice.Id, Amount = amount },
        transaction);

    if (updated == 0)
    {
        transaction.Rollback();
        int count = await connection.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM finance.Payments WHERE InvoiceId = @Id",
            new { invoice.Id });
        Console.WriteLine($"rolled back: payment is more than the remaining amount (payments still {count})");
        return;
    }

    int closed = await connection.ExecuteAsync(
        "UPDATE finance.Invoices SET Status = @Paid WHERE Id = @Id AND PaidAmount >= TotalAmount",
        new { Paid = InvoicePaid, invoice.Id },
        transaction);
    var remaining = await connection.ExecuteScalarAsync<decimal>(
        "SELECT TotalAmount - PaidAmount FROM finance.Invoices WHERE Id = @Id",
        new { invoice.Id },
        transaction);

    transaction.Commit();
    Console.WriteLine(closed == 1
        ? $"payment {paymentId} recorded, invoice {invoice.InvoiceNumber} is fully paid"
        : $"payment {paymentId} recorded, remaining {remaining:N2} EGP");
}


Console.WriteLine("\n===== D09 =====");
using (var connection = new SqlConnection(connectionString))
{
    var stats = await connection.QueryAsync<TermStats>(
        """
        SELECT t.TermCode,
               COUNT(*) AS Enrolled,
               SUM(CASE WHEN es.Code = @Completed THEN 1 ELSE 0 END) AS Completed,
               SUM(CASE WHEN es.Code = @Failed THEN 1 ELSE 0 END) AS Failed,
               AVG(e.FinalScore) AS AverageScore
        FROM delivery.Enrollments e
        JOIN delivery.Sections s ON s.Id = e.SectionId
        JOIN academic.Courses c ON c.Id = s.CourseId
        JOIN delivery.AcademicTerms t ON t.Id = s.TermId
        JOIN ref.EnrollmentStatuses es ON es.Id = e.EnrollmentStatusId
        WHERE c.Code = @CourseCode
        GROUP BY t.TermCode, t.StartDate
        HAVING COUNT(*) >= @MinCount
        ORDER BY t.StartDate
        """,
        new { CourseCode = "CS101", Completed = "COMPLETED", Failed = "FAILED", MinCount = 20 });

    foreach (var row in stats)
        Console.WriteLine($"{row.TermCode} | {row.Enrolled} | {row.Completed} | {row.Failed} | {row.AverageScore:F2}");
}


Console.WriteLine("\n===== D10 =====");
string[] codes = ["CS999", "OLD101", "OLD102"];
for (int run = 1; run <= 2; run++)
{
    using var connection = new SqlConnection(connectionString);
    int retired = await connection.ExecuteAsync(
        "UPDATE academic.Courses SET IsActive = 0 WHERE Code IN @Codes AND IsActive = 1",
        new { Codes = codes });
    Console.WriteLine($"{(run == 1 ? "first" : "second")}: {retired} course(s) retired");
}


Console.WriteLine("\n===== B01 =====");
BulkSave.Setup();

using (var connection = new SqlConnection(connectionString))
{
    await connection.OpenAsync();

    var students = (await connection.QueryAsync<StudentGpa>(
        "SELECT StudentNumber, CurrentGpa FROM [identity].StudentProfiles",
        commandTimeout: 120)).ToList();
    var knownNumbers = students.Select(student => student.StudentNumber)
        .ToHashSet(StringComparer.OrdinalIgnoreCase);
    var currentGpa = students.ToDictionary(
        student => student.StudentNumber, student => student.CurrentGpa, StringComparer.OrdinalIgnoreCase);

    using var workbook = new XLWorkbook(Path.Combine(AppContext.BaseDirectory, "student-updates.xlsx"));
    var sheet = workbook.Worksheet("Students");

    var updates = new Dictionary<string, StudentUpdate>(StringComparer.OrdinalIgnoreCase);
    int total = 0, unknown = 0, invalidGpa = 0, duplicates = 0;

    foreach (var row in sheet.RowsUsed().Skip(1))
    {
        total++;
        string number = row.Cell(1).GetString().Trim();
        string gpaText = row.Cell(2).GetString().Trim();
        string phone = row.Cell(3).GetString().Trim();

        if (!knownNumbers.Contains(number))
        {
            unknown++;
            Console.WriteLine($"rejected row {row.RowNumber()}: unknown student number {number}");
            continue;
        }

        decimal? gpa;
        if (gpaText.Length == 0)
        {
            gpa = currentGpa[number];
        }
        else if (decimal.TryParse(gpaText, NumberStyles.Number, CultureInfo.InvariantCulture, out var value)
                 && value is >= 0 and <= 4)
        {
            gpa = value;
        }
        else
        {
            invalidGpa++;
            Console.WriteLine($"rejected row {row.RowNumber()}: invalid GPA '{gpaText}'");
            continue;
        }

        if (updates.ContainsKey(number)) duplicates++;
        updates[number] = new StudentUpdate(number, gpa, phone.Length == 0 ? null : phone);
    }

    int updated = await BulkSave.UpdateStudentsAsync(connection, updates.Values);

    Console.WriteLine($"Rows in file | {total:N0}");
    Console.WriteLine($"Rejected | {unknown + invalidGpa} ({unknown} unknown student number, {invalidGpa} invalid GPA)");
    Console.WriteLine($"Duplicates removed | {duplicates}");
    Console.WriteLine($"Sent to database | {updates.Count:N0}");
    Console.WriteLine($"Updated in database | {updated:N0}");
}
