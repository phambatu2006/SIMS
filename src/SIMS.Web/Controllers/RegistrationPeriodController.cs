
using System.ComponentModel.DataAnnotations;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

using SIMS.Application.Authorization;
using SIMS.Application.Contracts.RegistrationPeriods;
using SIMS.Application.Interfaces.Services;

namespace SIMS.Web.Controllers;

public sealed class RegistrationPeriodController : Controller
{
    // ==========================================
    // 1. Dependencies
    // ==========================================

    private readonly IRegistrationPeriodService
        _periodService;

    private readonly IRegistrationPeriodLookupService
        _lookupService;

    // ==========================================
    // 2. Constructor
    // ==========================================

    public RegistrationPeriodController(
        IRegistrationPeriodService periodService,
        IRegistrationPeriodLookupService lookupService)
    {
        _periodService = periodService ??
            throw new ArgumentNullException(
                nameof(periodService));

        _lookupService = lookupService ??
            throw new ArgumentNullException(
                nameof(lookupService));
    }

    // ==========================================
    // 3. GET: /RegistrationPeriod
    // ==========================================

    [HttpGet]
    [Authorize(
        Policy = RegistrationPeriodPermissions.View)]
    public async Task<IActionResult> Index(
        CancellationToken cancellationToken)
    {
        var periods = await _periodService.GetAllAsync(
            cancellationToken);

        await LoadSemestersAsync(cancellationToken);

        return View(periods);
    }

    // ==========================================
    // 4. GET: /RegistrationPeriod/Search
    // ==========================================

    [HttpGet]
    [Authorize(
        Policy = RegistrationPeriodPermissions.View)]
    public async Task<IActionResult> Search(
        int? semesterId,
        string? status,
        string? keyword,
        CancellationToken cancellationToken)
    {
        ViewBag.SelectedSemesterId = semesterId;
        ViewBag.SelectedStatus = status;
        ViewBag.Keyword = keyword;

        await LoadSemestersAsync(cancellationToken);

        try
        {
            var periods = await _periodService.SearchAsync(
                semesterId,
                status,
                keyword,
                cancellationToken);

            return View("Index", periods);
        }
        catch (ValidationException ex)
        {
            ModelState.AddModelError(
                string.Empty,
                ex.Message);

            return View(
                "Index",
                Array.Empty<RegistrationPeriodDto>());
        }
    }

    // ==========================================
    // 5. GET: /RegistrationPeriod/Details/1
    // ==========================================

    [HttpGet]
    [Authorize(
        Policy = RegistrationPeriodPermissions.View)]
    public async Task<IActionResult> Details(
        int id,
        CancellationToken cancellationToken)
    {
        if (id <= 0)
            return BadRequest();

        var period = await _periodService.GetByIdAsync(
            id,
            cancellationToken);

        if (period == null)
            return NotFound();

        await LoadSemestersAsync(cancellationToken);

        return View(period);
    }

    // ==========================================
    // 6. GET: /RegistrationPeriod/Create
    // ==========================================

    [HttpGet]
    [Authorize(
        Policy = RegistrationPeriodPermissions.Manage)]
    public async Task<IActionResult> Create(
        CancellationToken cancellationToken)
    {
        await LoadSemestersAsync(cancellationToken);

        return View(new CreateRegistrationPeriodRequest());
    }

    // ==========================================
    // 7. POST: /RegistrationPeriod/Create
    // ==========================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(
        Policy = RegistrationPeriodPermissions.Manage)]
    public async Task<IActionResult> Create(
        CreateRegistrationPeriodRequest request,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            await LoadSemestersAsync(cancellationToken);

            return View(request);
        }

        try
        {
            await _periodService.CreateAsync(
                request,
                cancellationToken);

            TempData["SuccessMessage"] =
                "Registration period created successfully.";

            return RedirectToAction(nameof(Index));
        }
        catch (ValidationException ex)
        {
            ModelState.AddModelError(
                string.Empty,
                ex.Message);

            await LoadSemestersAsync(cancellationToken);

            return View(request);
        }
    }

    // ==========================================
    // 8. GET: /RegistrationPeriod/Edit/1
    // ==========================================

    [HttpGet]
    [Authorize(
        Policy = RegistrationPeriodPermissions.Manage)]
    public async Task<IActionResult> Edit(
        int id,
        CancellationToken cancellationToken)
    {
        if (id <= 0)
            return BadRequest();

        var period = await _periodService.GetByIdAsync(
            id,
            cancellationToken);

        if (period == null)
            return NotFound();

        // Only Planned periods may be edited.
        if (period.Status != "Planned")
        {
            TempData["ErrorMessage"] =
                "Only Planned registration periods can be edited.";

            return RedirectToAction(
                nameof(Details),
                new { id });
        }

        var request = new UpdateRegistrationPeriodRequest
        {
            RegistrationPeriodId =
                period.RegistrationPeriodId,

            SemesterId = period.SemesterId,

            PeriodName = period.PeriodName,

            StartAt = period.StartAt,

            EndAt = period.EndAt
        };

        await LoadSemestersAsync(cancellationToken);

        return View(request);
    }

    // ==========================================
    // 9. POST: /RegistrationPeriod/Edit/1
    // ==========================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(
        Policy = RegistrationPeriodPermissions.Manage)]
    public async Task<IActionResult> Edit(
        int id,
        UpdateRegistrationPeriodRequest request,
        CancellationToken cancellationToken)
    {
        if (id <= 0 ||
            id != request.RegistrationPeriodId)
        {
            return BadRequest();
        }

        if (!ModelState.IsValid)
        {
            await LoadSemestersAsync(cancellationToken);

            return View(request);
        }

        try
        {
            var updated = await _periodService.UpdateAsync(
                request,
                cancellationToken);

            if (!updated)
                return NotFound();

            TempData["SuccessMessage"] =
                "Registration period updated successfully.";

            return RedirectToAction(
                nameof(Details),
                new { id });
        }
        catch (ValidationException ex)
        {
            ModelState.AddModelError(
                string.Empty,
                ex.Message);

            await LoadSemestersAsync(cancellationToken);

            return View(request);
        }
    }

    // ==========================================
    // 10. GET: /RegistrationPeriod/ChangeStatus/1
    // ==========================================

    [HttpGet]
    [Authorize(
        Policy = RegistrationPeriodPermissions.Manage)]
    public async Task<IActionResult> ChangeStatus(
        int id,
        CancellationToken cancellationToken)
    {
        if (id <= 0)
            return BadRequest();

        var period = await _periodService.GetByIdAsync(
            id,
            cancellationToken);

        if (period == null)
            return NotFound();

        var request =
            new UpdateRegistrationPeriodStatusRequest
            {
                RegistrationPeriodId =
                    period.RegistrationPeriodId,

                Status = period.Status
            };

        ViewBag.RegistrationPeriod = period;

        await LoadSemestersAsync(cancellationToken);

        return View(request);
    }

    // ==========================================
    // 11. POST: /RegistrationPeriod/ChangeStatus/1
    // ==========================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(
        Policy = RegistrationPeriodPermissions.Manage)]
    public async Task<IActionResult> ChangeStatus(
        int id,
        UpdateRegistrationPeriodStatusRequest request,
        CancellationToken cancellationToken)
    {
        if (id <= 0 ||
            id != request.RegistrationPeriodId)
        {
            return BadRequest();
        }

        if (!ModelState.IsValid)
        {
            var exists = await PrepareStatusViewAsync(
                id,
                cancellationToken);

            if (!exists)
                return NotFound();

            return View(request);
        }

        try
        {
            var updated =
                await _periodService.UpdateStatusAsync(
                    request,
                    cancellationToken);

            if (!updated)
                return NotFound();

            TempData["SuccessMessage"] =
                "Registration period status updated successfully.";

            return RedirectToAction(
                nameof(Details),
                new { id });
        }
        catch (ValidationException ex)
        {
            ModelState.AddModelError(
                string.Empty,
                ex.Message);

            var exists = await PrepareStatusViewAsync(
                id,
                cancellationToken);

            if (!exists)
                return NotFound();

            return View(request);
        }
    }

    // ==========================================
    // 12. Load Semester Dropdown
    // ==========================================

    private async Task LoadSemestersAsync(
        CancellationToken cancellationToken)
    {
        var semesters = await _lookupService
            .GetSemestersAsync(cancellationToken);

        ViewBag.Semesters = new SelectList(
            semesters,
            nameof(RegistrationPeriodSemesterItem.SemesterId),
            nameof(RegistrationPeriodSemesterItem.DisplayName));
    }

    // ==========================================
    // 13. Prepare ChangeStatus View
    // ==========================================

    private async Task<bool> PrepareStatusViewAsync(
        int registrationPeriodId,
        CancellationToken cancellationToken)
    {
        var period = await _periodService.GetByIdAsync(
            registrationPeriodId,
            cancellationToken);

        if (period == null)
            return false;

        ViewBag.RegistrationPeriod = period;

        await LoadSemestersAsync(cancellationToken);

        return true;
    }
}
