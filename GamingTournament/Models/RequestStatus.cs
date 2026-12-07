namespace GamingTournament.Models;

// Статусите на заявките (TeamJoinRequest и CoachRequest).
// Константи вместо "Pending" на 40 места: грешка като
// RequestStatus.Aproved не се компилира, а "Aproved" би се компилирал.
// Остават текст (не enum като MatchStatus), защото колоната в базата
// е текст и CHECK ограничението проверява точно тези три стойности
public static class RequestStatus
{
    public const string Pending = "Pending";

    public const string Approved = "Approved";

    public const string Rejected = "Rejected";
}
