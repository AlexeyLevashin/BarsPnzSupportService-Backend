namespace Application.Authentication;

public class LoginOptions
{
    // Неверных попыток ввода пароля до блокировки
    public int MaxFailedAttempts { get; set; } = 5;

    // Длительность блокировки в минутах
    public int LockoutMinutes { get; set; } = 15;
}
