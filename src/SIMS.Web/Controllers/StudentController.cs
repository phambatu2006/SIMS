
using System.ComponentModel.DataAnnotations;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

using SIMS.Application.Authorization;
using SIMS.Application.Contracts.Common;
using SIMS.Application.Contracts.Students;
using SIMS.Application.Interfaces.Services;

namespace SIMS.Web.Controllers;

public sealed class StudentController : Controller
{
    private const int StudentPageSize = 20;

    // ==========================================
    // 1. Dependencies
    // ==========================================

    private readonly IStudentService _studentService;

    private readonly IAdministrativeClassService
        _administrativeClassService;

    // ==========================================
    // 2. Constructor
    // ==========================================

    public StudentController(
        IStudentService studentService,
        IAdministrativeClassService administrativeClassService)
    {
        _studentService = studentService
            ?? throw new ArgumentNullException(
                nameof(studentService));

        _administrativeClassService =
            administrativeClassService
            ?? throw new ArgumentNullException(
                nameof(administrativeClassService));
    }

    // ==========================================
    // 3. GET: /Student
    // Student List
    // ==========================================

    [HttpGet]
    [Authorize(Policy = StudentPermissions.View)]
    public async Task<IActionResult> Index(
        CancellationToken cancellationToken,
        [FromQuery] int pageNumber = 1)
    {
        var request = new StudentSearchRequest();
        var students = await _studentService
            .GetPageAsync(request, pageNumber, StudentPageSize, cancellationToken);

        await LoadAdministrativeClassesAsync(
            cancellationToken);

        ViewBag.SearchRequest = request;

        return View(students);
    }

    // ==========================================
    // 4. GET: /Student/Search
    // Search & Filter Student
    // ==========================================

    [HttpGet]
    [Authorize(Policy = StudentPermissions.View)]
    public async Task<IActionResult> Search(
        [FromQuery] StudentSearchRequest request,
        CancellationToken cancellationToken,
        [FromQuery] int pageNumber = 1)
    {
        // Preserve the selected search conditions.
        ViewBag.SearchRequest = request;

        // Reload class dropdown for the search form.
        await LoadAdministrativeClassesAsync(
            cancellationToken);

        // Reject invalid search conditions.
        if (!ModelState.IsValid)
        {
            return View(
                "Index",
                new PaginatedList<StudentDto>([], 0, 1, StudentPageSize));
        }

        try
        {
            // Execute search through Application Service.
            var students = await _studentService
                .GetPageAsync(
                    request,
                    pageNumber,
                    StudentPageSize,
                    cancellationToken);

            // Reuse the existing Student List view.
            return View("Index", students);
        }
        catch (ValidationException ex)
        {
            ModelState.AddModelError(
                string.Empty,
                ex.Message);

            return View(
                "Index",
                new PaginatedList<StudentDto>([], 0, 1, StudentPageSize));
        }
    }

    // ==========================================
    // 5. GET: /Student/Details/1
    // Student Details
    // ==========================================

    [HttpGet]
    [Authorize(Policy = StudentPermissions.View)]
    public async Task<IActionResult> Details(
        int id,
        CancellationToken cancellationToken)
    {
        if (id <= 0)
        {
            return BadRequest();
        }

        var student = await _studentService
            .GetByIdAsync(
                id,
                cancellationToken);

        if (student == null)
        {
            return NotFound();
        }

        return View(student);
    }

    // ==========================================
    // 6. GET: /Student/Create
    // Create Student Form
    // ==========================================

    [HttpGet]
    [Authorize(Policy = StudentPermissions.Create)]
    public async Task<IActionResult> Create(
        CancellationToken cancellationToken)
    {
        await LoadAdministrativeClassesAsync(
            cancellationToken);

        return View(new CreateStudentRequest());
    }

    // ==========================================
    // 7. POST: /Student/Create
    // Save New Student
    // ==========================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = StudentPermissions.Create)]
    public async Task<IActionResult> Create(
        CreateStudentRequest request,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            await LoadAdministrativeClassesAsync(
                cancellationToken);

            return View(request);
        }

        try
        {
            var createdStudent = await _studentService
                .CreateAsync(
                    request,
                    cancellationToken);

            TempData["SuccessMessage"] =
                $"Student {createdStudent.StudentCode} " +
                "was created successfully.";

            return RedirectToAction(nameof(Index));
        }
        catch (ValidationException ex)
        {
            ModelState.AddModelError(
                string.Empty,
                ex.Message);

            await LoadAdministrativeClassesAsync(
                cancellationToken);

            return View(request);
        }
    }

    // ==========================================
    // 8. GET: /Student/Edit/1
    // Edit Student Form
    // ==========================================

    [HttpGet]
    [Authorize(Policy = StudentPermissions.Update)]
    public async Task<IActionResult> Edit(
        int id,
        CancellationToken cancellationToken)
    {
        // Validate Student ID.
        if (id <= 0)
        {
            return BadRequest();
        }

        // Find student.
        var student = await _studentService
            .GetByIdAsync(
                id,
                cancellationToken);

        if (student == null)
        {
            return NotFound();
        }

        // Map Student DTO to UpdateStudentRequest.
        var request = new UpdateStudentRequest
        {
            StudentId = student.StudentId,
            StudentCode = student.StudentCode,
            FullName = student.FullName,
            Email = student.Email,
            Phone = student.Phone,
            ClassId = student.ClassId,
            Status = student.Status
        };

        // Load administrative classes.
        await LoadAdministrativeClassesAsync(
            cancellationToken);

        return View(request);
    }

    // ==========================================
    // 9. POST: /Student/Edit/1
    // Update Existing Student
    // ==========================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = StudentPermissions.Update)]
    public async Task<IActionResult> Edit(
        int id,
        UpdateStudentRequest request,
        CancellationToken cancellationToken)
    {
        // Validate route ID.
        if (id <= 0)
        {
            return BadRequest();
        }

        // Ensure route and form IDs match.
        if (id != request.StudentId)
        {
            return BadRequest();
        }

        // Validate submitted data.
        if (!ModelState.IsValid)
        {
            await LoadAdministrativeClassesAsync(
                cancellationToken);

            return View(request);
        }

        try
        {
            // Perform business update.
            var updated = await _studentService
                .UpdateAsync(
                    request,
                    cancellationToken);

            if (!updated)
            {
                return NotFound();
            }

            TempData["SuccessMessage"] =
                $"Student {request.StudentCode} " +
                "was updated successfully.";

            return RedirectToAction(nameof(Index));
        }
        catch (ValidationException ex)
        {
            ModelState.AddModelError(
                string.Empty,
                ex.Message);

            await LoadAdministrativeClassesAsync(
                cancellationToken);

            return View(request);
        }
    }

    // ==========================================
    // 10. Administrative Class Dropdown
    // ==========================================

    private async Task LoadAdministrativeClassesAsync(
        CancellationToken cancellationToken)
    {
        var classes = await _administrativeClassService
            .GetAllAsync(cancellationToken);

        ViewBag.ClassOptions = classes
            .Select(c => new SelectListItem
            {
                Value = c.ClassId.ToString(),
                Text = c.ClassName
            })
            .ToList();
    }
}
