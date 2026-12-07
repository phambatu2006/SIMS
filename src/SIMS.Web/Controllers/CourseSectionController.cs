
using System.ComponentModel.DataAnnotations;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

using SIMS.Application.Authorization;
using SIMS.Application.Contracts.CourseSections;
using SIMS.Application.Interfaces.Services;

namespace SIMS.Web.Controllers;

public sealed class CourseSectionController : Controller
{
    // ==========================================
    // 1. Dependencies
    // ==========================================

    private readonly ICourseSectionService
        _sectionService;

    private readonly ICourseSectionLookupService
        _lookupService;

    // ==========================================
    // 2. Constructor
    // ==========================================

    public CourseSectionController(
        ICourseSectionService sectionService,
        ICourseSectionLookupService lookupService)
    {
        _sectionService = sectionService
            ?? throw new ArgumentNullException(
                nameof(sectionService));

        _lookupService = lookupService
            ?? throw new ArgumentNullException(
                nameof(lookupService));
    }

    // ==========================================
    // 3. GET: /CourseSection
    // ==========================================

    [HttpGet]
    [Authorize(
        Policy = CourseSectionPermissions.View)]
    public async Task<IActionResult> Index(
        CancellationToken cancellationToken)
    {
        var sections = await _sectionService
            .GetAllAsync(cancellationToken);

        await LoadDropdownsAsync(cancellationToken);

        return View(sections);
    }

    // ==========================================
    // 4. GET: /CourseSection/Search
    // ==========================================

    [HttpGet]
    [Authorize(
        Policy = CourseSectionPermissions.View)]
    public async Task<IActionResult> Search(
        string? keyword,
        int? courseId,
        int? semesterId,
        int? lecturerId,
        string? status,
        CancellationToken cancellationToken)
    {
        ViewBag.Keyword = keyword;
        ViewBag.CourseId = courseId;
        ViewBag.SemesterId = semesterId;
        ViewBag.LecturerId = lecturerId;
        ViewBag.Status = status;

        await LoadDropdownsAsync(cancellationToken);

        try
        {
            var sections = await _sectionService
                .SearchAsync(
                    keyword,
                    courseId,
                    semesterId,
                    lecturerId,
                    status,
                    cancellationToken);

            return View("Index", sections);
        }
        catch (ValidationException ex)
        {
            ModelState.AddModelError(
                string.Empty,
                ex.Message);

            return View(
                "Index",
                Array.Empty<CourseSectionDto>());
        }
    }

    // ==========================================
    // 5. GET: /CourseSection/Details/1
    // ==========================================

    [HttpGet]
    [Authorize(
        Policy = CourseSectionPermissions.View)]
    public async Task<IActionResult> Details(
        int id,
        CancellationToken cancellationToken)
    {
        if (id <= 0)
        {
            return BadRequest();
        }

        var section = await _sectionService
            .GetByIdAsync(
                id,
                cancellationToken);

        if (section == null)
        {
            return NotFound();
        }

        await LoadDropdownsAsync(cancellationToken);

        return View(section);
    }

    // ==========================================
    // 6. GET: /CourseSection/Create
    // ==========================================

    [HttpGet]
    [Authorize(
        Policy = CourseSectionPermissions.Manage)]
    public async Task<IActionResult> Create(
        CancellationToken cancellationToken)
    {
        await LoadDropdownsAsync(cancellationToken);

        var model = new CreateCourseSectionRequest
        {
            Status = "Open"
        };

        return View(model);
    }

    // ==========================================
    // 7. POST: /CourseSection/Create
    // ==========================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(
        Policy = CourseSectionPermissions.Manage)]
    public async Task<IActionResult> Create(
        CreateCourseSectionRequest request,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            await LoadDropdownsAsync(cancellationToken);

            return View(request);
        }

        try
        {
            await _sectionService.CreateAsync(
                request,
                cancellationToken);

            TempData["SuccessMessage"] =
                "Course section created successfully.";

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
    // 8. GET: /CourseSection/Edit/1
    // ==========================================

    [HttpGet]
    [Authorize(
        Policy = CourseSectionPermissions.Manage)]
    public async Task<IActionResult> Edit(
        int id,
        CancellationToken cancellationToken)
    {
        if (id <= 0)
        {
            return BadRequest();
        }

        var section = await _sectionService
            .GetByIdAsync(
                id,
                cancellationToken);

        if (section == null)
        {
            return NotFound();
        }

        var request = new UpdateCourseSectionRequest
        {
            SectionId = section.SectionId,
            SectionCode = section.SectionCode,
            CourseId = section.CourseId,
            SemesterId = section.SemesterId,
            LecturerId = section.LecturerId,
            Capacity = section.Capacity,
            Status = section.Status
        };

        await LoadDropdownsAsync(cancellationToken);

        return View(request);
    }

    // ==========================================
    // 9. POST: /CourseSection/Edit/1
    // ==========================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(
        Policy = CourseSectionPermissions.Manage)]
    public async Task<IActionResult> Edit(
        int id,
        UpdateCourseSectionRequest request,
        CancellationToken cancellationToken)
    {
        if (id <= 0 ||
            id != request.SectionId)
        {
            return BadRequest();
        }

        if (!ModelState.IsValid)
        {
            await LoadDropdownsAsync(cancellationToken);

            return View(request);
        }

        try
        {
            var updated = await _sectionService
                .UpdateAsync(
                    request,
                    cancellationToken);

            if (!updated)
            {
                return NotFound();
            }

            TempData["SuccessMessage"] =
                "Course section updated successfully.";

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
    // 10. Load dropdown data
    // ==========================================

    private async Task LoadDropdownsAsync(
        CancellationToken cancellationToken)
    {
        var courses = await _lookupService
            .GetCoursesAsync(cancellationToken);

        var semesters = await _lookupService
            .GetSemestersAsync(cancellationToken);

        var lecturers = await _lookupService
            .GetLecturersAsync(cancellationToken);

        // Courses dropdown
        ViewBag.Courses = new SelectList(
            courses,
            nameof(CourseSectionLookupItem.Id),
            nameof(CourseSectionLookupItem.DisplayName));

        // Semesters dropdown
        ViewBag.Semesters = new SelectList(
            semesters,
            nameof(CourseSectionLookupItem.Id),
            nameof(CourseSectionLookupItem.DisplayName));

        // Lecturers dropdown
        ViewBag.Lecturers = new SelectList(
            lecturers,
            nameof(CourseSectionLookupItem.Id),
            nameof(CourseSectionLookupItem.DisplayName));
    }
}
