using Clips.Domain.Models;
using Clips.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Clips.UnitTests.TestSupport;

public static class TestUserManagerFactory
{
    public const string TestToken = "test-token";

    public static UserManager<User> Create(ApplicationDbContext context)
    {
        var options = new IdentityOptions();
        var tokenProvider = new TestUserTwoFactorTokenProvider();

        foreach (var providerName in new[]
                 {
                     TokenOptions.DefaultProvider,
                     TokenOptions.DefaultEmailProvider,
                     TokenOptions.DefaultPhoneProvider,
                     TokenOptions.DefaultAuthenticatorProvider
                 })
        {
            options.Tokens.ProviderMap[providerName] =
                new TokenProviderDescriptor(typeof(TestUserTwoFactorTokenProvider))
                {
                    ProviderInstance = tokenProvider
                };
        }

        var store = new UserStore<User, IdentityRole, ApplicationDbContext>(context);
        var services = new ServiceCollection().BuildServiceProvider();

        return new UserManager<User>(
            store,
            Options.Create(options),
            new PasswordHasher<User>(),
            [new UserValidator<User>()],
            [new PasswordValidator<User>()],
            new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(),
            services,
            NullLogger<UserManager<User>>.Instance);
    }

    private sealed class TestUserTwoFactorTokenProvider : IUserTwoFactorTokenProvider<User>
    {
        public Task<string> GenerateAsync(
            string purpose,
            UserManager<User> manager,
            User user)
        {
            return Task.FromResult(TestToken);
        }

        public Task<bool> ValidateAsync(
            string purpose,
            string token,
            UserManager<User> manager,
            User user)
        {
            return Task.FromResult(token == TestToken);
        }

        public Task<bool> CanGenerateTwoFactorTokenAsync(
            UserManager<User> manager,
            User user)
        {
            return Task.FromResult(true);
        }
    }
}
