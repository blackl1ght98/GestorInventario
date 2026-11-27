using GestorInventario.Application.Interfaces.Authentication;
using GestorInventario.Application.Interfaces.BackgroundServices;
using GestorInventario.Application.Interfaces.Caching;
using GestorInventario.Application.Interfaces.Data;
using GestorInventario.Application.Interfaces.EmailServices;
using GestorInventario.Application.Interfaces.Infrastructure.Paypal;
using GestorInventario.Application.Interfaces.Infrastructure.Paypal.Refunds;
using GestorInventario.Application.Interfaces.Infrastructure.Paypal.Subscriptions;
using GestorInventario.Application.Interfaces.MetodosPaginacion;
using GestorInventario.Application.Interfaces.Renderer;
using GestorInventario.Application.Interfaces.Renderer.Barcode;
using GestorInventario.Application.Interfaces.Repositories;
using GestorInventario.Application.Interfaces.Resilience;
using GestorInventario.Application.Interfaces.SendNotification.Email;
using GestorInventario.Application.Interfaces.Services;
using GestorInventario.Application.Interfaces.Web;
using GestorInventario.Application.PaginationMethods;
using GestorInventario.Application.Services;
using GestorInventario.Application.Services.Authentication;
using GestorInventario.Application.Services.BackgroundServices;
using GestorInventario.Application.Services.BarcodeService;
using GestorInventario.Application.Services.Files;
using GestorInventario.Application.Services.Navigation;
using GestorInventario.Application.Services.Orders;
using GestorInventario.Application.Services.Payment;
using GestorInventario.Application.Services.PDFService;
using GestorInventario.Application.Services.Plans;
using GestorInventario.Application.Services.Products;
using GestorInventario.Application.Services.Provider;
using GestorInventario.Application.Services.Refunds;
using GestorInventario.Application.Services.ShopCart;
using GestorInventario.Application.Services.Subscription;
using GestorInventario.Application.Services.Syncs;
using GestorInventario.Application.Services.User;
using GestorInventario.Infrastructure.Authentication;
using GestorInventario.Infrastructure.Authentication.Hash;
using GestorInventario.Infrastructure.Authentication.Middleware;
using GestorInventario.Infrastructure.Authentication.Jwt;
using GestorInventario.Infrastructure.Authentication.Resolvers;
using GestorInventario.Infrastructure.BackgroundServices;
using GestorInventario.Infrastructure.Caching;
using GestorInventario.Infrastructure.Data;
using GestorInventario.Infrastructure.Interfaces;
using GestorInventario.Infrastructure.Interfaces.Middleware;
using GestorInventario.Infrastructure.Notifications.Email.EmailServices;
using GestorInventario.Infrastructure.Notifications.InternalNotification;
using GestorInventario.Infrastructure.Notifications.SendNotification.Email;
using GestorInventario.Infrastructure.Notifications.SendNotification.Telegram;
using GestorInventario.Infrastructure.Paypal;
using GestorInventario.Infrastructure.Paypal.Order;
using GestorInventario.Infrastructure.Paypal.Refunds;
using GestorInventario.Infrastructure.Paypal.Subscriptions;
using GestorInventario.Infrastructure.Renderers;
using GestorInventario.Infrastructure.Renderers.PDF;
using GestorInventario.Infrastructure.Repositories.AdminRepository;
using GestorInventario.Infrastructure.Repositories.NotificacionRepository;
using GestorInventario.Infrastructure.Repositories.OrderRepository;
using GestorInventario.Infrastructure.Repositories.PaymentRepository;
using GestorInventario.Infrastructure.Repositories.PaypalRepository;
using GestorInventario.Infrastructure.Repositories.ProductRepository;
using GestorInventario.Infrastructure.Repositories.ProviderRepository;
using GestorInventario.Infrastructure.Repositories.RembolsoRepository;
using GestorInventario.Infrastructure.Repositories.RoleRepository;
using GestorInventario.Infrastructure.Repositories.ShopCartRepository;
using GestorInventario.Infrastructure.Resilience;
using GestorInventario.Infrastructure.Services;
using GestorInventario.Shared.Utilities;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;


namespace GestorInventario.Composition
{
    public static class DependencyInjectionExtensions
    {
        // 1. CAPA DE DATOS: Solo Repositorios y Unit of Work
        public static IServiceCollection AddRepositories(this IServiceCollection services)
        {
            services.AddScoped<IRoleRepository, RoleRepository>();
            services.AddScoped<IShopCartRepository, ShopCartRepository>();
            services.AddScoped<IUserRepository, UserRepository>();
            services.AddScoped<IOrderRepository, OrderRepository>();
            services.AddScoped<IProductRepository, ProductRepository>();
            services.AddScoped<IRefundRepository, RefundRepository>();
            services.AddScoped<IProviderRepository, ProviderRepository>();
            services.AddScoped<IPaypalRepository, PaypalRepository>();
            services.AddScoped<IPaymentRepository, PaymentRepository>();
            services.AddScoped<INotificationRepository, NotificationRepository>();
            services.AddScoped<IUnitOfWork, UnitOfWork>();
            services.AddScoped<IBaseEmail, BaseEmail>();
            return services;
        }

        // 2. CAPA de LÓGICA DE NEGOCIO: Servicios de Aplicación
   
        public static IServiceCollection AddApplicationServices(this IServiceCollection services)
        {
            // Servicios de Auth y Seguridad
            services.AddScoped<ITokenService, TokenService>();
      
            services.AddScoped<IAuthService, AuthService>();           
         
            services.AddScoped<ILoginService, LoginService>();
            
            services.AddScoped<ILoginStrategyResolver, LoginStrategyResolver>();
            services.AddScoped<IAuthenticationMiddlewareStrategy, AuthenticationStrategy>();
           
            
            // Servicios de Notificaciones y Documentos
            services.AddScoped<IEmailService, EmailService>();
            services.AddScoped<IPdfService, PdfService>();
            services.AddScoped<IBarCodeService, BarCodeService>();
            services.AddScoped<IStockCheckService, StockCheckService>();
            services.AddScoped<ICartCleanupService,CartCleanupService>();

            // Servicios de Gestión (Core Business)
            services.AddScoped<IUserService, UserService>();
            services.AddScoped<IPasswordResetService, PasswordResetService>();
            services.AddScoped<IProductService, ProductService>();
            services.AddScoped<IOrderService, OrderService>();
            services.AddScoped<IPaymentService, PaymentService>();
            services.AddScoped<IShopCartService, ShopCartService>();
            services.AddScoped<INotificationService, NotificationService>();
            services.AddScoped<IRefundService,RefundService>();
            services.AddScoped<IProviderService, ProviderService>();
            // Otros servicios de aplicación
            services.AddScoped<IRefundNotification, RefundNotification>();
            services.AddScoped<IPlanService, PlanService>();
            services.AddScoped<ISubscriptionService, SubscriptionService>();
            services.AddScoped<ISyncService, SyncService>();
            services.AddScoped<INavigationService, NavigationService>();
            services.AddHttpClient<ICallMeBotService, CallMeBotService>();
            return services;
        }

     
        // 3. SERVICIOS SINGLETON (Sin estado)
        public static IServiceCollection AddSingletonServices(this IServiceCollection services)
        {
            // --- Integraciones de Pagos (PayPal) ---
            services.AddSingleton<IPayPalHttpClient, PayPalHttpClient>();
            services.AddSingleton<IPaypalOrderService, PaypalOrderService>();
            services.AddSingleton<IPaypalOrderTrackingService, PaypalOrderTrackingService>();
            services.AddSingleton<IPaypalSubscriptionService, PaypalSubscriptionService>();
            services.AddSingleton<IPaypalRefundService, PaypalRefundService>();
            services.AddSingleton<IPayPalInvoiceRenderer, PayPalInvoicePdfRenderer>();
           
            // --- Resiliencia y Manejo de Fallos (Políticas) ---
            services.AddSingleton<IPolicyExecutor, PolicyExecutor>();
            services.AddSingleton<PolicyHandler>();

            // --- UI, Paginación y Localización ---
            services.AddSingleton<IPaginationService, PaginationService>();
            services.AddSingleton<IPageLinkGenerator, PageLinkGenerator>();
            services.AddSingleton<CultureHelper>();

            // --- Seguridad y Gestión de Archivos/Media ---
            services.AddSingleton<IHashService, HashService>();
            services.AddSingleton<IGestorArchivos, GestorArchivosService>();
            services.AddSingleton<IImageOptimizerService, ImageOptimizerService>();

            // --- Infraestructura y Utilidades del Sistema ---
         
            services.AddSingleton<ICurrentUserAccessor, CurrentUserAccessor>();
            services.AddSingleton<IBackgroundTaskQueue, BackgroundTaskQueue>();
            services.AddSingleton<IUrlService, UrlService>();
            services.AddSingleton<IBarCodeImageRenderer, BarCodeImageRenderer>();
            services.AddSingleton<IBarCodeImageStorage, BarCodeImageStorage>();


            //-- Tokens --
            services.AddSingleton<IJwtTokenSettings,JwtTokenSettings>();
            services.AddSingleton<IJwtTokenGenerator, JwtTokenGenerator>();
            services.AddSingleton<ISigningCredentialsProvider, SigningCredentialsProvider>();
            services.AddSingleton<ITokenValidationKeyProvider, TokenValidationKeyProvider>();
            return services;
        }

        // 4. SERVICIOS DE FONDO
        public static IServiceCollection AddBackgroundServices(this IServiceCollection services)
        {
            services.AddHostedService<StockCheckBackgroundService>();
            services.AddHostedService<NotificacionCleanupService>();
            services.AddHostedService<CartCleanupBackgroundService>();
            services.AddHostedService<LimpiezaPedidosExpiradosService>();
            return services;
        }
        //5. SERVICIOS QUE REQUIEREN CONFIGURACION MANUAL
        public static IServiceCollection AddHybridCacheService(this IServiceCollection services, bool useRedis)
        {
           
            services.AddSingleton<IHybridCacheService, HybridCacheService>(provider =>
            {
                var redis = provider.GetRequiredService<IDistributedCache>();
                var memoryCache = provider.GetRequiredService<IMemoryCache>();
             
                IConnectionMultiplexer connectionMultiplexer = null;
                if (useRedis)
                {
                    connectionMultiplexer = provider.GetService<IConnectionMultiplexer>();
                }
                return new HybridCacheService(redis,memoryCache,connectionMultiplexer);

            });
       
            return services;
        }
    }
}