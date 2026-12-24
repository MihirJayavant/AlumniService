namespace Alumni.Network.Exams;

public sealed record ExamResponse : Exam
{

}

public static class ExamResponseMapper
{
    extension(ExamEntity exam)
    {
        public ExamResponse ToExamResponse() =>
        new()
        {
            ExamId = exam.ExamId,
            ExamName = exam.ExamName,
            Score = exam.Score,
            Year = exam.Year,
        };
    }
}
