
using System.ComponentModel.DataAnnotations;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using SIMS.Application.Authorization;
using SIMS.Application.Contracts.Faculties;
using SIMS.Application.Interfaces.Services;

namespace SIMS.Web.Controllers;

public sealed class FacultyController : Controller
{
    // ==========================================
    // 1. Dependencies
    // ==========================================

    private readonly IFacultyService _facultyService;

    // ==========================================
    // 2. Constructor
    // ==========================================

    public FacultyController(
        IFacultyService facultyService)
    {
        _facultyService = facultyService
            ?? throw new ArgumentNullException(
                nameof(facultyService));
    }

    // ==========================================
    // 3. GET: /Faculty
    // Faculty List
    // ==========================================

    [HttpGet]
    [Authorize(Policy = FacultyPermissions.View)]
    public async Task<IActionResult> Index(
        CancellationToken cancellationToken)
    {
        var faculties = await _facultyService
            .GetAllAsync(cancellationToken);

        ViewBag.Keyword = string.Empty;

        return View(faculties);
    }

    // ==========================================
    // 4. GET: /Faculty/Search
    // Search Faculties
    // ==========================================

    [HttpGet]
    [Authorize(Policy = FacultyPermissions.View)]
    public async Task<IActionResult> Search(
        string? keyword,
        CancellationToken cancellationToken)
    {
        ViewBag.Keyword = keyword ?? string.Empty;

        try
        {
            var faculties = await _facultyService
                .SearchAsync(
                    keyword,
                    cancellationToken);

            return View("Index", faculties);
        }
        catch (ValidationException ex)
        {
            ModelState.AddModelError(
                string.Empty,
                ex.Message);

            return View(
                "Index",
                Array.Empty<FacultyDto>());
        }
    }

    // ==========================================
    // 5. GET: /Faculty/Details/1
    // Faculty Details
    // ==========================================

    [HttpGet]
    [Authorize(Policy = FacultyPermissions.View)]
    public async Task<IActionResult> Details(
        int id,
        CancellationToken cancellationToken)
    {
        if (id <= 0)
        {
            return BadRequest();
        }

        var faculty = await _facultyService
            .GetByIdAsync(
                id,
                cancellationToken);

        if (faculty == null)
        {
            return NotFound();
        }

        return View(faculty);
    }

    // ==========================================
    // 6. GET: /Faculty/Create
    // Create Faculty Form
    // ==========================================

    [HttpGet]
    [Authorize(Policy = FacultyPermissions.Create)]
    public IActionResult Create()
    {
        return View(new CreateFacultyRequest());
    }

    // ==========================================
    // 7. POST: /Faculty/Create
    // Create New Faculty
    // ==========================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = FacultyPermissions.Create)]
    public async Task<IActionResult> Create(
        CreateFacultyRequest request,
        CancellationToken cancellationToken)
    {
        // Validate submitted data.
        if (!ModelState.IsValid)
        {
            return View(request);
        }

        try
        {
            // Create faculty through Application Service.
            var createdFaculty = await _facultyService
                .CreateAsync(
                    request,
                    cancellationToken);

            TempData["SuccessMessage"] =
                $"Faculty {createdFaculty.FacultyName} " +
                "was created successfully.";

            return RedirectToAction(nameof(Index));
        }
        catch (ValidationException ex)
        {
            ModelState.AddModelError(
                string.Empty,
                ex.Message);

            return View(request);
        }
    }

    // ==========================================
    // 8. GET: /Faculty/Edit/1
    // Edit Faculty Form
    // ==========================================

    [HttpGet]
    [Authorize(Policy = FacultyPermissions.Update)]
    public async Task<IActionResult> Edit(
        int id,
        CancellationToken cancellationToken)
    {
        if (id <= 0)
        {
            return BadRequest();
        }

        var faculty = await _facultyService
            .GetByIdAsync(
                id,
                cancellationToken);

        if (faculty == null)
        {
            return NotFound();
        }

        // Map FacultyDto to UpdateFacultyRequest.
        var request = new UpdateFacultyRequest
        {
            FacultyId = faculty.FacultyId,
            FacultyName = faculty.FacultyName
        };

        return View(request);
    }

    // ==========================================
    // 9. POST: /Faculty/Edit/1
    // Update Existing Faculty
    // ==========================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = FacultyPermissions.Update)]
    public async Task<IActionResult> Edit(
        int id,
        UpdateFacultyRequest request,
        CancellationToken cancellationToken)
    {
        // Validate route ID.
        if (id <= 0)
        {
            return BadRequest();
        }

        // Ensure route and form IDs match.
        if (id != request.FacultyId)
        {
            return BadRequest();
        }

        // Validate submitted data.
        if (!ModelState.IsValid)
        {
            return View(request);
        }

        try
        {
            var updated = await _facultyService
                .UpdateAsync(
                    request,
                    cancellationToken);

            if (!updated)
            {
                return NotFound();
            }

            TempData["SuccessMessage"] =
                $"Faculty {request.FacultyName} " +
                "was updated successfully.";

            return RedirectToAction(nameof(Index));
        }
        catch (ValidationException ex)
        {
            ModelState.AddModelError(
                string.Empty,
                ex.Message);

            return View(request);
        }
    }
}
