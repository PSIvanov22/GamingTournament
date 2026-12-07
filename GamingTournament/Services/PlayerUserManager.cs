using GamingTournament.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace GamingTournament.Services;

// Всеки нов потребител получава роля "Player".
// Страницата за регистрация е от пакета Identity UI и не е в проекта,
// затова не променяме нея, а UserManager-а, който тя извиква.
// Регистриран е в Program.cs с .AddUserManager<PlayerUserManager>()
public class PlayerUserManager : UserManager<ApplicationUser>
{
    public const string PlayerRole = "Player";

    // същите параметри като в UserManager - всичко отива в base
    public PlayerUserManager(
        IUserStore<ApplicationUser> store,
        IOptions<IdentityOptions> optionsAccessor,
        IPasswordHasher<ApplicationUser> passwordHasher,
        IEnumerable<IUserValidator<ApplicationUser>> userValidators,
        IEnumerable<IPasswordValidator<ApplicationUser>> passwordValidators,
        ILookupNormalizer keyNormalizer,
        IdentityErrorDescriber errors,
        IServiceProvider services,
        ILogger<UserManager<ApplicationUser>> logger)
        : base(
            store,
            optionsAccessor,
            passwordHasher,
            userValidators,
            passwordValidators,
            keyNormalizer,
            errors,
            services,
            logger)
    {
    }

    // Извиква се от регистрацията, от SeedData и при създаване на админа
    public override async Task<IdentityResult> CreateAsync(
        ApplicationUser user,
        string password)
    {
        // base. - иначе методът ще извика сам себе си
        IdentityResult result =
            await base.CreateAsync(user, password);

        if (result.Succeeded)
        {
            await AddToRoleAsync(user, PlayerRole);
        }

        return result;
    }
}
