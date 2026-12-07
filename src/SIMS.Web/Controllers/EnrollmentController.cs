
using System.ComponentModel.DataAnnotations;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

using SIMS.Application.Authorization;
using SIMS.Application.Contracts.Enrollments;
using SIMS.Application.Interfaces.Services;

namespace SIMS.Web.Controllers;

public sealed class EnrollmentController : Controller
{
    // ==========================================
    // 1. Dependencies
    // ==========================================

    private readonly IEnrollmentService
        _enrollmentService;

    private readonly IEnrollmentLookupService
        _lookupService;

    // ==========================================
    // 2. Constructor
    // ==========================================

    public EnrollmentController(
        IEnrollmentService enrollmentService,
        IEnrollmentLookupService lookupService)
    {
        _enrollmentService = enrollmentService
            ?? throw new ArgumentNullException(
                nameof(enrollmentService));

        _lookupService = lookupService
            ?? throw new ArgumentNullException(
                nameof(lookupService));
    }

    // ==========================================
    // 3. GET: /Enrollment
    // ==========================================

    [HttpGet]
    [Authorize(Policy = EnrollmentPermissions.View)]
    public async Task<IActionResult> Index(
        CancellationToken cancellationToken)
    {
        var enrollments = await _enrollmentService
            .GetAllAsync(cancellationToken);

        await LoadDropdownsAsync(cancellationToken);

        return View(enrollments);
    }

    // ==========================================
    // 4. GET: /Enrollment/Search
    // ==========================================

    [HttpGet]
    [Authorize(Policy = EnrollmentPermissions.View)]
    public async Task<IActionResult> Search(
        int? studentId,
        int? sectionId,
        string? status,
        CancellationToken cancellationToken)
    {
        ViewBag.StudentId = studentId;
        ViewBag.SectionId = sectionId;
        ViewBag.Status = status;

        await LoadDropdownsAsync(cancellationToken);

        try
        {
            var enrollments = await _enrollmentService
                .SearchAsync(
                    studentId,
                    sectionId,
                    status,
                    cancellationToken);

            return View("Index", enrollments);
        }
        catch (ValidationException ex)
        {
            ModelState.AddModelError(
                string.Empty,
                ex.Message);

            return View(
                "Index",
                Array.Empty<EnrollmentDto>());
        }
    }

    // ==========================================
    // 5. GET: /Enrollment/Details/1
    // ==========================================

    [HttpGet]
    [Authorize(Policy = EnrollmentPermissions.View)]
    public async Task<IActionResult> Details(
        long id,
        CancellationToken cancellationToken)
    {
        if (id <= 0)
            return BadRequest();

        var enrollment = await _enrollmentService
            .GetByIdAsync(
                id,
                cancellationToken);

        if (enrollment == null)
            return NotFound();

        await LoadDropdownsAsync(cancellationToken);

        return View(enrollment);
    }

    // ==========================================
    // 6. GET: /Enrollment/Create
    // ==========================================

    [HttpGet]
    [Authorize(Policy = EnrollmentPermissions.Manage)]
    public async Task<IActionResult> Create(
        CancellationToken cancellationToken)
    {
        await LoadDropdownsAsync(cancellationToken);

        return View(new CreateEnrollmentRequest());
    }

    // ==========================================
    // 7. POST: /Enrollment/Create
    // ==========================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = EnrollmentPermissions.Manage)]
    public async Task<IActionResult> Create(
        CreateEnrollmentRequest request,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            await LoadDropdownsAsync(cancellationToken);

            return View(request);
        }

        try
        {
            await _enrollmentService.CreateAsync(
                request,
                cancellationToken);

            TempData["SuccessMessage"] =
                "Enrollment created successfully.";

            return RedirectToAction(nameof(Index));
        }
        catch (ValidationException ex)
        {
            ModelState.AddModelError(
                string.Empty,
                ex.Message);

            await LoadDropdownsAsync(cancellationToken);

            return View(request);
        }
    }

    // ==========================================
    // 8. GET: /Enrollment/UpdateStatus/1
    // ==========================================

    [HttpGet]
    [Authorize(Policy = EnrollmentPermissions.Manage)]
    public async Task<IActionResult> UpdateStatus(
        long id,
        CancellationToken cancellationToken)
    {
        if (id <= 0)
            return BadRequest();

        var enrollment = await _enrollmentService
            .GetByIdAsync(
                id,
                cancellationToken);

        if (enrollment == null)
            return NotFound();

        var request = new UpdateEnrollmentStatusRequest
        {
            EnrollmentId = enrollment.EnrollmentId,
            RegistrationStatus =
                enrollment.RegistrationStatus
        };

        ViewBag.Enrollment = enrollment;

        await LoadDropdownsAsync(cancellationToken);

        return View(request);
    }

    // ==========================================
    // 9. POST: /Enrollment/UpdateStatus/1
    // ==========================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = EnrollmentPermissions.Manage)]
    public async Task<IActionResult> UpdateStatus(
        long id,
        UpdateEnrollmentStatusRequest request,
        CancellationToken cancellationToken)
    {
        if (id <= 0 ||
            id != request.EnrollmentId)
        {
            return BadRequest();
        }

        if (!ModelState.IsValid)
        {
            await PrepareUpdateStatusViewAsync(
                request.EnrollmentId,
                cancellationToken);

            return View(request);
        }

        try
        {
            var updated = await _enrollmentService
                .UpdateStatusAsync(
                    request,
                    cancellationToken);

            if (!updated)
                return NotFound();

            TempData["SuccessMessage"] =
                "Enrollment status updated successfully.";

            return RedirectToAction(nameof(Index));
        }
        catch (ValidationException ex)
        {
            ModelState.AddModelError(
                string.Empty,
                ex.Message);

            await PrepareUpdateStatusViewAsync(
                request.EnrollmentId,
                cancellationToken);

            return View(request);
        }
    }

    // ==========================================
    // 10. Load Student and Section Dropdowns
    // ==========================================

    private async Task LoadDropdownsAsync(
        CancellationToken cancellationToken)
    {
        var students = await _lookupService
            .GetStudentsAsync(cancellationToken);

        var sections = await _lookupService
            .GetSectionsAsync(cancellationToken);

        ViewBag.Students = new SelectList(
            students,
            nameof(EnrollmentLookupItem.Id),
            nameof(EnrollmentLookupItem.DisplayName));

        ViewBag.Sections = new SelectList(
            sections,
            nameof(EnrollmentLookupItem.Id),
            nameof(EnrollmentLookupItem.DisplayName));
    }

    // ==========================================
    // 11. Prepare Update Status View
    // ==========================================

    private async Task PrepareUpdateStatusViewAsync(
        long enrollmentId,
        CancellationToken cancellationToken)
    {
        ViewBag.Enrollment = await _enrollmentService
            .GetByIdAsync(
                enrollmentId,
                cancellationToken);

        await LoadDropdownsAsync(cancellationToken);
    }
}
