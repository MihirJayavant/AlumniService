namespace Alumni.Network.Exams;

public record Exam
{
    public required Guid ExamId { get; init; }
    public required string ExamName { get; init; }
    public required int Score { get; init; }
    public required int Year { get; init; }
}
