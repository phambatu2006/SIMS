
using System.ComponentModel.DataAnnotations;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using SIMS.Application.Authorization;
using SIMS.Application.Contracts.Courses;
using SIMS.Application.Interfaces.Services;

namespace SIMS.Web.Controllers;

public sealed class CourseController : Controller
{
    // ==========================================
    // 1. Dependency
    // ==========================================

    private readonly ICourseService _courseService;

    // ==========================================
    // 2. Constructor
    // ==========================================

    public CourseController(ICourseService courseService)
    {
        _courseService = courseService
            ?? throw new ArgumentNullException(
                nameof(courseService));
    }

    // ==========================================
    // 3. GET: /Course
    // Course List
    // ==========================================

    [HttpGet]
    [Authorize(Policy = CoursePermissions.View)]
    public async Task<IActionResult> Index(
        CancellationToken cancellationToken)
    {
        var courses = await _courseService
            .GetAllAsync(cancellationToken);

        ViewBag.Keyword = string.Empty;

        return View(courses);
    }

    // ==========================================
    // 4. GET: /Course/Search
    // Search Courses
    // ==========================================

    [HttpGet]
    [Authorize(Policy = CoursePermissions.View)]
    public async Task<IActionResult> Search(
        string? keyword,
        CancellationToken cancellationToken)
    {
        ViewBag.Keyword = keyword ?? string.Empty;

        var courses = await _courseService
            .SearchAsync(
                keyword,
                cancellationToken);

        return View("Index", courses);
    }

    // ==========================================
    // 5. GET: /Course/Details/1
    // Course Details
    // ==========================================

    [HttpGet]
    [Authorize(Policy = CoursePermissions.View)]
    public async Task<IActionResult> Details(
        int id,
        CancellationToken cancellationToken)
    {
        if (id <= 0)
        {
            return BadRequest();
        }

        var course = await _courseService
            .GetByIdAsync(
                id,
                cancellationToken);

        if (course == null)
        {
            return NotFound();
        }

        return View(course);
    }

    // ==========================================
    // 6. GET: /Course/Create
    // Create Course Form
    // ==========================================

    [HttpGet]
    [Authorize(Policy = CoursePermissions.Create)]
    public IActionResult Create()
    {
        return View(new CreateCourseRequest());
    }

    // ==========================================
    // 7. POST: /Course/Create
    // Create New Course
    // ==========================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = CoursePermissions.Create)]
    public async Task<IActionResult> Create(
        CreateCourseRequest request,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(request);
        }

        try
        {
            var createdCourse = await _courseService
                .CreateAsync(
                    request,
                    cancellationToken);

            TempData["SuccessMessage"] =
                $"Course {createdCourse.CourseCode} " +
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
    // 8. GET: /Course/Edit/1
    // Edit Course Form
    // ==========================================

    [HttpGet]
    [Authorize(Policy = CoursePermissions.Update)]
    public async Task<IActionResult> Edit(
        int id,
        CancellationToken cancellationToken)
    {
        if (id <= 0)
        {
            return BadRequest();
        }

        var course = await _courseService
            .GetByIdAsync(
                id,
                cancellationToken);

        if (course == null)
        {
            return NotFound();
        }

        var request = new UpdateCourseRequest
        {
            CourseId = course.CourseId,
            CourseCode = course.CourseCode,
            CourseName = course.CourseName,
            Credits = course.Credits
        };

        return View(request);
    }

    // ==========================================
    // 9. POST: /Course/Edit/1
    // Update Existing Course
    // ==========================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = CoursePermissions.Update)]
    public async Task<IActionResult> Edit(
        int id,
        UpdateCourseRequest request,
        CancellationToken cancellationToken)
    {
        if (id <= 0)
        {
            return BadRequest();
        }

        // Prevent route ID / form ID mismatch.
        if (id != request.CourseId)
        {
            return BadRequest();
        }

        if (!ModelState.IsValid)
        {
            return View(request);
        }

        try
        {
            var updated = await _courseService
                .UpdateAsync(
                    request,
                    cancellationToken);

            if (!updated)
            {
                return NotFound();
            }

            TempData["SuccessMessage"] =
                $"Course {request.CourseCode} " +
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
