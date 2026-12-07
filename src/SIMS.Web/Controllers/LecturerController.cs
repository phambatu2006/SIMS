
using System.ComponentModel.DataAnnotations;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

using SIMS.Application.Authorization;
using SIMS.Application.Contracts.Lecturers;
using SIMS.Application.Interfaces.Services;

namespace SIMS.Web.Controllers;

public sealed class LecturerController : Controller
{
    // ==========================================
    // 1. Dependencies
    // ==========================================

    private readonly ILecturerService _lecturerService;

    private readonly IFacultyLookupService _facultyLookupService;

    // ==========================================
    // 2. Constructor
    // ==========================================

    public LecturerController(
        ILecturerService lecturerService,
        IFacultyLookupService facultyLookupService)
    {
        _lecturerService = lecturerService
            ?? throw new ArgumentNullException(
                nameof(lecturerService));

        _facultyLookupService = facultyLookupService
            ?? throw new ArgumentNullException(
                nameof(facultyLookupService));
    }

    // ==========================================
    // 3. GET: /Lecturer
    // ==========================================

    [HttpGet]
    [Authorize(Policy = LecturerPermissions.View)]
    public async Task<IActionResult> Index(
        CancellationToken cancellationToken)
    {
        var lecturers = await _lecturerService
            .GetAllAsync(cancellationToken);

        await LoadFacultyOptionsAsync(cancellationToken);

        ViewBag.Keyword = null;
        ViewBag.SelectedFacultyId = null;
        ViewBag.SelectedStatus = null;

        return View(lecturers);
    }

    // ==========================================
    // 4. GET: /Lecturer/Search
    // ==========================================

    [HttpGet]
    [Authorize(Policy = LecturerPermissions.View)]
    public async Task<IActionResult> Search(
        string? keyword,
        int? facultyId,
        string? status,
        CancellationToken cancellationToken)
    {
        ViewBag.Keyword = keyword;
        ViewBag.SelectedFacultyId = facultyId;
        ViewBag.SelectedStatus = status;

        await LoadFacultyOptionsAsync(cancellationToken);

        try
        {
            var lecturers = await _lecturerService
                .SearchAsync(
                    keyword,
                    facultyId,
                    status,
                    cancellationToken);

            return View("Index", lecturers);
        }
        catch (ValidationException ex)
        {
            ModelState.AddModelError(
                string.Empty,
                ex.Message);

            return View(
                "Index",
                Array.Empty<LecturerDto>());
        }
    }

    // ==========================================
    // 5. GET: /Lecturer/Details/1
    // ==========================================

    [HttpGet]
    [Authorize(Policy = LecturerPermissions.View)]
    public async Task<IActionResult> Details(
        int id,
        CancellationToken cancellationToken)
    {
        if (id <= 0)
        {
            return BadRequest();
        }

        var lecturer = await _lecturerService
            .GetByIdAsync(id, cancellationToken);

        if (lecturer == null)
        {
            return NotFound();
        }

        var faculties = await _facultyLookupService
            .GetAllAsync(cancellationToken);

        ViewBag.FacultyName = faculties
            .FirstOrDefault(f =>
                f.FacultyId == lecturer.FacultyId)?
            .FacultyName ?? "Unknown";

        return View(lecturer);
    }

    // ==========================================
    // 6. GET: /Lecturer/Create
    // ==========================================

    [HttpGet]
    [Authorize(Policy = LecturerPermissions.Create)]
    public async Task<IActionResult> Create(
        CancellationToken cancellationToken)
    {
        await LoadFacultyOptionsAsync(cancellationToken);

        return View(new CreateLecturerRequest
        {
            Status = "Active"
        });
    }

    // ==========================================
    // 7. POST: /Lecturer/Create
    // ==========================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = LecturerPermissions.Create)]
    public async Task<IActionResult> Create(
        CreateLecturerRequest request,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            await LoadFacultyOptionsAsync(cancellationToken);

            return View(request);
        }

        try
        {
            var lecturer = await _lecturerService
                .CreateAsync(request, cancellationToken);

            TempData["SuccessMessage"] =
                $"Lecturer {lecturer.LecturerCode} " +
                "was created successfully.";

            return RedirectToAction(nameof(Index));
        }
        catch (ValidationException ex)
        {
            ModelState.AddModelError(
                string.Empty,
                ex.Message);

            await LoadFacultyOptionsAsync(cancellationToken);

            return View(request);
        }
    }

    // ==========================================
    // 8. GET: /Lecturer/Edit/1
    // ==========================================

    [HttpGet]
    [Authorize(Policy = LecturerPermissions.Update)]
    public async Task<IActionResult> Edit(
        int id,
        CancellationToken cancellationToken)
    {
        if (id <= 0)
        {
            return BadRequest();
        }

        var lecturer = await _lecturerService
            .GetByIdAsync(id, cancellationToken);

        if (lecturer == null)
        {
            return NotFound();
        }

        var request = new UpdateLecturerRequest
        {
            LecturerId = lecturer.LecturerId,
            LecturerCode = lecturer.LecturerCode,
            FullName = lecturer.FullName,
            Email = lecturer.Email,
            FacultyId = lecturer.FacultyId,
            Status = lecturer.Status
        };

        await LoadFacultyOptionsAsync(cancellationToken);

        return View(request);
    }

    // ==========================================
    // 9. POST: /Lecturer/Edit/1
    // ==========================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = LecturerPermissions.Update)]
    public async Task<IActionResult> Edit(
        int id,
        UpdateLecturerRequest request,
        CancellationToken cancellationToken)
    {
        if (id <= 0 || id != request.LecturerId)
        {
            return BadRequest();
        }

        if (!ModelState.IsValid)
        {
            await LoadFacultyOptionsAsync(cancellationToken);

            return View(request);
        }

        try
        {
            var updated = await _lecturerService
                .UpdateAsync(request, cancellationToken);

            if (!updated)
            {
                return NotFound();
            }

            TempData["SuccessMessage"] =
                $"Lecturer {request.LecturerCode} " +
                "was updated successfully.";

            return RedirectToAction(nameof(Index));
        }
        catch (ValidationException ex)
        {
            ModelState.AddModelError(
                string.Empty,
                ex.Message);

            await LoadFacultyOptionsAsync(cancellationToken);

            return View(request);
        }
    }

    // ==========================================
    // 10. Faculty Dropdown
    // ==========================================

    private async Task LoadFacultyOptionsAsync(
        CancellationToken cancellationToken)
    {
        var faculties = await _facultyLookupService
            .GetAllAsync(cancellationToken);

        ViewBag.FacultyOptions = faculties
            .Select(f => new SelectListItem
            {
                Value = f.FacultyId.ToString(),
                Text = f.FacultyName
            })
            .ToList();
    }
}
