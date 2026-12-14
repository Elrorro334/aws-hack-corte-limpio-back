using Amazon.CDK;
using Amazon.CDK.AWS.Cognito;
using Constructs;

namespace CorteLimpio.Infra.Constructos;

public sealed class Identidad : Construct
{
    public Identidad(Construct scope, string id, ConfiguracionStack configuracion) : base(scope, id)
    {
        ArgumentNullException.ThrowIfNull(configuracion);

        if (configuracion.UrlsCallback.Count == 0 || configuracion.UrlsLogout.Count == 0)
        {
            throw new ArgumentException("Se requieren URLs de callback y de cierre de sesión.", nameof(configuracion));
        }

        var stack = Stack.Of(this);

        UserPool = new UserPool(this, "Usuarios", new UserPoolProps
        {
            UserPoolName = "corte-limpio",
            FeaturePlan = FeaturePlan.ESSENTIALS,
            SelfSignUpEnabled = true,
            SignInAliases = new SignInAliases { Email = true },
            SignInCaseSensitive = false,
            AutoVerify = new AutoVerifiedAttrs { Email = true },
            StandardAttributes = new StandardAttributes
            {
                Email = new StandardAttribute { Required = true, Mutable = true }
            },
            // Cada usuario decide si activa TOTP desde su perfil; quien lo activa siempre lo usa al entrar.
            Mfa = Mfa.OPTIONAL,
            MfaSecondFactor = new MfaSecondFactor { Otp = true, Sms = false },
            PasswordPolicy = new PasswordPolicy
            {
                MinLength = 12,
                RequireLowercase = true,
                RequireUppercase = true,
                RequireDigits = true,
                RequireSymbols = true,
                TempPasswordValidity = Duration.Days(1)
            },
            AccountRecovery = AccountRecovery.EMAIL_ONLY,
            DeletionProtection = configuracion.ConservarDatos,
            RemovalPolicy = configuracion.ConservarDatos ? RemovalPolicy.RETAIN : RemovalPolicy.DESTROY
        });

        Cliente = UserPool.AddClient("ClienteWeb", new UserPoolClientOptions
        {
            UserPoolClientName = "corte-limpio-web",
            GenerateSecret = false,
            AuthFlows = new AuthFlow { UserSrp = false, UserPassword = false, AdminUserPassword = false, Custom = false },
            OAuth = new OAuthSettings
            {
                Flows = new OAuthFlows { AuthorizationCodeGrant = true, ImplicitCodeGrant = false },
                // COGNITO_ADMIN permite que el usuario administre solo su propio TOTP con su token de acceso.
                Scopes = [OAuthScope.OPENID, OAuthScope.EMAIL, OAuthScope.PROFILE, OAuthScope.COGNITO_ADMIN],
                CallbackUrls = [.. configuracion.UrlsCallback],
                LogoutUrls = [.. configuracion.UrlsLogout]
            },
            SupportedIdentityProviders = [UserPoolClientIdentityProvider.COGNITO],
            PreventUserExistenceErrors = true,
            EnableTokenRevocation = true,
            AccessTokenValidity = Duration.Hours(1),
            IdTokenValidity = Duration.Hours(1),
            RefreshTokenValidity = Duration.Days(7)
        });

        var prefijo = configuracion.PrefijoDominioCognito
            ?? (Token.IsUnresolved(stack.Account) ? "corte-limpio-dev" : $"corte-limpio-{stack.Account}");

        Dominio = UserPool.AddDomain("Dominio", new UserPoolDomainOptions
        {
            CognitoDomain = new CognitoDomainOptions { DomainPrefix = prefijo },
            ManagedLoginVersion = ManagedLoginVersion.NEWER_MANAGED_LOGIN
        });

        Marca = new CfnManagedLoginBranding(this, "Marca", new CfnManagedLoginBrandingProps
        {
            UserPoolId = UserPool.UserPoolId,
            ClientId = Cliente.UserPoolClientId,
            UseCognitoProvidedValues = false,
            Settings = RecursosIncrustados.Json("managed-login-settings.json"),
            Assets = new object[]
            {
                new CfnManagedLoginBranding.AssetTypeProperty
                {
                    Category = "FORM_LOGO",
                    ColorMode = "LIGHT",
                    Extension = "PNG",
                    Bytes = Convert.ToBase64String(RecursosIncrustados.Bytes("logo-corte-limpio.png"))
                }
            }
        });
        Marca.Node.AddDependency(Dominio);

        Emisor = $"https://cognito-idp.{stack.Region}.amazonaws.com/{UserPool.UserPoolId}";
    }

    public UserPool UserPool { get; }

    public UserPoolClient Cliente { get; }

    public UserPoolDomain Dominio { get; }

    public CfnManagedLoginBranding Marca { get; }

    public string Emisor { get; }
}
