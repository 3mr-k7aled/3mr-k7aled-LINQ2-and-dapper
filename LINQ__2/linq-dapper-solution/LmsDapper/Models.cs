namespace LmsDapper;

public record CourseRow(string Code, string Title, decimal CreditHours, string DepartmentName);
public record LoginUser(long Id, string FirstName, byte Status);
public record Dashboard(int ActiveStudents, int OpenSections, int UnpaidInvoices);
public record TermStats(string TermCode, int Enrolled, int Completed, int Failed, decimal? AverageScore);
public record SectionRow(string SectionCode, string CourseCode, string CourseTitle, int Students);
public record OpenInvoice(long Id, decimal Remaining);
public record StudentUpdate(string StudentNumber, decimal? CurrentGpa, string? EmergencyContactPhone);
public record StudentGpa(string StudentNumber, decimal? CurrentGpa);

public class Course
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Title { get; set; } = "";
}

public class Section
{
    public long Id { get; set; }
    public int CourseId { get; set; }
    public string SectionCode { get; set; } = "";
    public Course Course { get; set; } = null!;
}

public class Invoice
{
    public long Id { get; set; }
    public string InvoiceNumber { get; set; } = "";
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public StudentProfile Student { get; set; } = null!;
}

public class StudentProfile
{
    public string StudentNumber { get; set; } = "";
    public User User { get; set; } = null!;
}

public class User
{
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string Email { get; set; } = "";
}
