using System;
using System.Globalization;
using Microsoft.AspNetCore.Localization;
using SIMS.Web.Localization;
using System.Threading.RateLimiting;

using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.RateLimiting;

using SIMS.Application;
using SIMS.Application.Authorization;
using SIMS.Application.Interfaces;
using SIMS.Application.Interfaces.Repositories;
using SIMS.Application.Interfaces.Services;
using SIMS.Application.Services;

using SIMS.Infrastructure;
using SIMS.Infrastructure.Repositories;
using SIMS.Infrastructure.Services;
using SIMS.Infrastructure.Transactions;

using SIMS.Web.Security;

var builder = WebApplication.CreateBuilder(args);

// ==========================================
// 1. MVC
// ==========================================

builder.Services.AddControllersWithViews(options => options.Filters.Add<UiValidationFilter>());
builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    options.DefaultRequestCulture = new RequestCulture("en-US");
    options.SupportedCultures = [CultureInfo.GetCultureInfo("en-US")];
    options.SupportedUICultures =
        [CultureInfo.GetCultureInfo("en-US"), CultureInfo.GetCultureInfo("vi-VN")];
    options.RequestCultureProviders = [new CookieRequestCultureProvider()];
});

// ==========================================
// 2. APPLICATION & INFRASTRUCTURE
// ==========================================

builder.Services.AddApplication();

builder.Services.AddInfrastructure(
    builder.Configuration);

// GradeSheet Creation (additive; preserves existing Grade DI and workflows).
builder.Services.AddScoped<
    IGradeSheetCreationRepository,
    GradeSheetCreationRepository>();
builder.Services.AddScoped<GradeSheetCreationService>();

// ==========================================
// 3. ACCOUNT MANAGEMENT
// ==========================================

builder.Services.AddScoped<
    IUserAccountStatusRepository,
    UserAccountStatusRepository>();

builder.Services.AddScoped<
    IUserAccountLockService,
    UserAccountLockService>();

builder.Services.AddScoped<
    IUserAccountActivationService,
    UserAccountActivationService>();

builder.Services.AddScoped<
    IUserAccountEditService,
    UserAccountEditService>();

builder.Services.AddScoped<
    IUserAccountPasswordResetService,
    UserAccountPasswordResetService>();

// ==========================================
// 4. STUDENT ACCOUNT LINKING - NEW
// ==========================================

builder.Services.AddScoped<
    IStudentAccountLinkRepository,
    StudentAccountLinkRepository>();

builder.Services.AddScoped<
    StudentAccountLinkService>();
// ==========================================
// LECTURER ACCOUNT LINKING
// ==========================================

builder.Services.AddScoped<
    ILecturerAccountLinkRepository,
    LecturerAccountLinkRepository>();

builder.Services.AddScoped<
    LecturerAccountLinkService>();

// ==========================================
// 5. LECTURER MANAGEMENT
// ==========================================

builder.Services.AddScoped<
    ILecturerRepository,
    LecturerRepository>();

builder.Services.AddScoped<
    ILecturerService,
    LecturerService>();

// ==========================================
// 6. FACULTY MANAGEMENT
// ==========================================

builder.Services.AddScoped<
    IFacultyRepository,
    FacultyRepository>();

builder.Services.AddScoped<
    IFacultyLookupService,
    FacultyLookupService>();

builder.Services.AddScoped<
    IFacultyService,
    FacultyService>();

// ==========================================
// 7. COURSE MANAGEMENT
// ==========================================

builder.Services.AddScoped<
    ICourseRepository,
    CourseRepository>();

builder.Services.AddScoped<
    ICourseService,
    CourseService>();

// ==========================================
// 8. COURSE SECTION MANAGEMENT
// ==========================================

builder.Services.AddScoped<
    ICourseSectionRepository,
    CourseSectionRepository>();

builder.Services.AddScoped<
    ICourseSectionService,
    CourseSectionService>();

builder.Services.AddScoped<
    ICourseSectionLookupService,
    CourseSectionLookupService>();

// ==========================================
// 9. ENROLLMENT MANAGEMENT
// ==========================================

// Step 17: Read-only recurring timetable access.
builder.Services.AddScoped<
    IClassScheduleReadRepository,
    ClassScheduleReadRepository>();

// Step 17.2 - Class Schedule Management
builder.Services.AddScoped<
    IClassScheduleManagementRepository,
    ClassScheduleManagementRepository>();

builder.Services.AddScoped<
    IClassScheduleManagementService,
    ClassScheduleManagementService>();

builder.Services.AddScoped<
    IEnrollmentRepository,
    EnrollmentRepository>();

builder.Services.AddScoped<
    IEnrollmentService,
    EnrollmentService>();

// Step 21 - atomically synchronize new Enrollment with Draft GradeSheet entries.
builder.Services.AddScoped<
    IEnrollmentGradeEntrySyncRepository,
    EnrollmentGradeEntrySyncRepository>();

builder.Services.AddScoped<
    IEnrollmentRegistrationTransaction,
    EnrollmentRegistrationTransaction>();

builder.Services.AddScoped<
    IEnrollmentLookupService,
    EnrollmentLookupService>();

// ==========================================
// 10. REGISTRATION PERIOD MANAGEMENT
// ==========================================

builder.Services.AddScoped<
    IRegistrationPeriodRepository,
    RegistrationPeriodRepository>();

builder.Services.AddScoped<
    IRegistrationPeriodLookupService,
    RegistrationPeriodLookupService>();

builder.Services.AddScoped<
    IRegistrationPeriodTransaction,
    RegistrationPeriodTransaction>();

builder.Services.AddScoped<
    IRegistrationPeriodService>(sp =>
        new RegistrationPeriodService(
            sp.GetRequiredService<
                IRegistrationPeriodRepository>(),

            sp.GetRequiredService<
                IUnitOfWork>(),

            sp.GetRequiredService<
                IRegistrationPeriodTransaction>()));

// ==========================================
// 11. GRADE REPOSITORIES & TRANSACTION
// ==========================================

builder.Services.AddScoped<
    IGradeRepository,
    GradeRepository>();

builder.Services.AddScoped<
    IGradeSheetSubmissionReadinessRepository,
    GradeSheetSubmissionReadinessRepository>();

builder.Services.AddScoped<
    IGradeApprovalRecordRepository,
    GradeApprovalRecordRepository>();

builder.Services.AddScoped<
    IGradeOwnershipRepository,
    GradeOwnershipRepository>();

builder.Services.AddScoped<
    IGradeUserRoleRepository,
    GradeUserRoleRepository>();

builder.Services.AddScoped<
    IGradeTransaction,
    GradeTransaction>();

// ==========================================
// 12. GRADE AUTHORIZATION
// ==========================================

builder.Services.AddHttpContextAccessor();

builder.Services.AddScoped<
    GradeAuthorizationContextFactory>();

builder.Services.AddScoped<
    IGradeAuthorizationContextProvider,
    HttpGradeAuthorizationContextProvider>();

builder.Services.AddScoped<
    GradeOperationAuthorizationService>();

builder.Services.AddScoped<
    GradeAuthorizedWriteService>();

// ==========================================
// 13. GRADE SERVICE
// ==========================================

builder.Services.AddScoped<IGradeService>(sp =>
    new GradeService(
        sp.GetRequiredService<
            IGradeRepository>(),

        sp.GetRequiredService<
            IUnitOfWork>(),

        sp.GetRequiredService<
            IGradeTransaction>(),

        sp.GetRequiredService<
            IGradeSheetSubmissionReadinessRepository>(),

        sp.GetRequiredService<
            IGradeApprovalRecordRepository>(),

        sp.GetRequiredService<
            IGradeAuthorizationContextProvider>(),

        sp.GetRequiredService<
            GradeOperationAuthorizationService>()));

// ==========================================
// 14. GRADE PUBLISHING
// ==========================================

builder.Services.AddScoped<
    GradePublishingService>();

// ==========================================
// 15. STUDENT VIEW PUBLISHED GRADES
// ==========================================

builder.Services.AddScoped<
    IStudentPublishedGradeRepository,
    StudentPublishedGradeRepository>();

builder.Services.AddScoped<
    StudentPublishedGradeService>();
// Student My Profile
builder.Services.AddScoped<StudentProfileService>();
// ==========================================
// LECTURER MY PROFILE
// ==========================================

builder.Services.AddScoped<LecturerProfileService>();
// ==========================================
// 16. LOGIN ATTEMPTS
// ==========================================

builder.Services.AddScoped<
    ILoginAttemptRepository,
    LoginAttemptRepository>();

// ==========================================
// 17. COOKIE VALIDATION EVENTS
// ==========================================

builder.Services.AddScoped<
    SimsCookieAuthenticationEvents>();

// ==========================================
// 18. COOKIE AUTHENTICATION
// ==========================================

builder.Services
    .AddAuthentication(
        CookieAuthenticationDefaults
            .AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath =
            "/Account/Login";

        options.AccessDeniedPath =
            "/Account/AccessDenied";

        options.Cookie.Name =
            "SIMS.Auth";

        options.Cookie.HttpOnly =
            true;

        options.Cookie.SecurePolicy =
            CookieSecurePolicy.Always;

        options.Cookie.SameSite =
            SameSiteMode.Lax;

        options.ExpireTimeSpan =
            TimeSpan.FromMinutes(30);

        options.SlidingExpiration =
            true;

        options.EventsType =
            typeof(SimsCookieAuthenticationEvents);
    });

// ==========================================
// 19. AUTHORIZATION POLICIES
// ==========================================

builder.Services.AddAuthorization(options =>
{
    // --------------------------------------
    // STUDENT MANAGEMENT
    // --------------------------------------

    options.AddPolicy(
        StudentPermissions.View,
        policy =>
        {
            policy.RequireAuthenticatedUser();

            policy.RequireClaim(
                "Permission",
                StudentPermissions.View);
        });

    options.AddPolicy(
        StudentPermissions.Create,
        policy =>
        {
            policy.RequireAuthenticatedUser();

            policy.RequireClaim(
                "Permission",
                StudentPermissions.Create);
        });

    options.AddPolicy(
        StudentPermissions.Update,
        policy =>
        {
            policy.RequireAuthenticatedUser();

            policy.RequireClaim(
                "Permission",
                StudentPermissions.Update);
        });

    // --------------------------------------
    // ACCOUNT MANAGEMENT
    // --------------------------------------

    options.AddPolicy(
        "users.manage",
        policy =>
        {
            policy.RequireAuthenticatedUser();

            policy.RequireClaim(
                "Permission",
                "users.manage");
        });

    // --------------------------------------
    // LECTURER MANAGEMENT
    // --------------------------------------

    options.AddPolicy(
        LecturerPermissions.View,
        policy =>
        {
            policy.RequireAuthenticatedUser();

            policy.RequireClaim(
                "Permission",
                LecturerPermissions.View);
        });

    options.AddPolicy(
        LecturerPermissions.Manage,
        policy =>
        {
            policy.RequireAuthenticatedUser();

            policy.RequireClaim(
                "Permission",
                LecturerPermissions.Manage);
        });

    // --------------------------------------
    // FACULTY MANAGEMENT
    // --------------------------------------

    options.AddPolicy(
        FacultyPermissions.View,
        policy =>
        {
            policy.RequireAuthenticatedUser();

            policy.RequireClaim(
                "Permission",
                FacultyPermissions.View);
        });

    options.AddPolicy(
        FacultyPermissions.Manage,
        policy =>
        {
            policy.RequireAuthenticatedUser();

            policy.RequireClaim(
                "Permission",
                FacultyPermissions.Manage);
        });

    // --------------------------------------
    // COURSE MANAGEMENT
    // --------------------------------------

    options.AddPolicy(
        CoursePermissions.View,
        policy =>
        {
            policy.RequireAuthenticatedUser();

            policy.RequireClaim(
                "Permission",
                CoursePermissions.View);
        });

    options.AddPolicy(
        CoursePermissions.Manage,
        policy =>
        {
            policy.RequireAuthenticatedUser();

            policy.RequireClaim(
                "Permission",
                CoursePermissions.Manage);
        });

    // --------------------------------------
    // COURSE SECTION MANAGEMENT
    // --------------------------------------

    options.AddPolicy(
        CourseSectionPermissions.View,
        policy =>
        {
            policy.RequireAuthenticatedUser();

            policy.RequireClaim(
                "Permission",
                CourseSectionPermissions.View);
        });

    options.AddPolicy(
        CourseSectionPermissions.Manage,
        policy =>
        {
            policy.RequireAuthenticatedUser();

            policy.RequireClaim(
                "Permission",
                CourseSectionPermissions.Manage);
        });

    // --------------------------------------
    // ENROLLMENT MANAGEMENT
    // --------------------------------------

    options.AddPolicy(
        EnrollmentPermissions.View,
        policy =>
        {
            policy.RequireAuthenticatedUser();

            policy.RequireClaim(
                "Permission",
                EnrollmentPermissions.View);
        });

    options.AddPolicy(
        EnrollmentPermissions.Manage,
        policy =>
        {
            policy.RequireAuthenticatedUser();

            policy.RequireClaim(
                "Permission",
                EnrollmentPermissions.Manage);
        });

    // --------------------------------------
    // REGISTRATION PERIOD MANAGEMENT
    // --------------------------------------

    options.AddPolicy(
        RegistrationPeriodPermissions.View,
        policy =>
        {
            policy.RequireAuthenticatedUser();

            policy.RequireClaim(
                "Permission",
                RegistrationPeriodPermissions.View);
        });

    options.AddPolicy(
        RegistrationPeriodPermissions.Manage,
        policy =>
        {
            policy.RequireAuthenticatedUser();

            policy.RequireClaim(
                "Permission",
                RegistrationPeriodPermissions.Manage);
        });

    // --------------------------------------
    // GRADE MANAGEMENT
    // --------------------------------------

    options.AddPolicy(
        GradePermissions.View,
        policy =>
        {
            policy.RequireAuthenticatedUser();

            policy.RequireClaim(
                "Permission",
                GradePermissions.View);
        });

    options.AddPolicy(
        GradePermissions.Enter,
        policy =>
        {
            policy.RequireAuthenticatedUser();

            policy.RequireClaim(
                "Permission",
                GradePermissions.Enter);
        });

    options.AddPolicy(
        GradePermissions.Submit,
        policy =>
        {
            policy.RequireAuthenticatedUser();

            policy.RequireClaim(
                "Permission",
                GradePermissions.Submit);
        });

    options.AddPolicy(
        GradePermissions.Review,
        policy =>
        {
            policy.RequireAuthenticatedUser();

            policy.RequireClaim(
                "Permission",
                GradePermissions.Review);
        });

    options.AddPolicy(
        GradePermissions.Publish,
        policy =>
        {
            policy.RequireAuthenticatedUser();

            policy.RequireClaim(
                "Permission",
                GradePermissions.Publish);
        });
});

// ==========================================
// 20. LOGIN RATE LIMITING
// ==========================================

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode =
        StatusCodes.Status429TooManyRequests;

    options.AddPolicy(
        "login",
        context =>
        {
            var clientIp =
                context.Connection.RemoteIpAddress?
                    .ToString() ?? "unknown";

            return RateLimitPartition
                .GetFixedWindowLimiter(
                    partitionKey: clientIp,
                    factory: _ =>
                        new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = 10,

                            Window =
                                TimeSpan.FromMinutes(1),

                            QueueLimit = 0,

                            AutoReplenishment = true
                        });
        });
});

// ==========================================
// 21. BUILD APPLICATION
// ==========================================

var app = builder.Build();

// ==========================================
// 22. ERROR HANDLING
// ==========================================

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");

    app.UseHsts();
}

// ==========================================
// 23. HTTP PIPELINE
// ==========================================

app.UseHttpsRedirection();

app.UseRequestLocalization();

app.UseWhen(
    context =>
        HttpMethods.IsPost(
            context.Request.Method) &&
        context.Request.Path.Equals(
            "/Account/Login",
            StringComparison.OrdinalIgnoreCase),
    branch =>
    {
        branch.UseStatusCodePagesWithReExecute(
            "/RateLimitExceeded");
    });

app.UseRouting();

app.UseRateLimiter();

app.UseAuthentication();

app.UseAuthorization();

// ==========================================
// 24. STATIC ASSETS & HEALTH CHECK
// ==========================================

app.MapStaticAssets();

app.MapHealthChecks("/health");

// ==========================================
// 25. MVC ROUTES
// ==========================================

app.MapControllerRoute(
    name: "default",
    pattern:
        "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

// ==========================================
// 26. RUN
// ==========================================

app.Run();
