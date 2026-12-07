using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using SIMS.Application.Authorization;
using SIMS.Application.Contracts.Schedules;
using SIMS.Application.Interfaces.Services;

namespace SIMS.Web.Controllers;

public sealed class ClassScheduleController : Controller
{
    private readonly IClassScheduleManagementService _schedules;
    private readonly ICourseSectionService _sections;

    public ClassScheduleController(IClassScheduleManagementService schedules, ICourseSectionService sections)
    {
        _schedules = schedules ?? throw new ArgumentNullException(nameof(schedules));
        _sections = sections ?? throw new ArgumentNullException(nameof(sections));
    }

    [HttpGet, Authorize(Policy = CourseSectionPermissions.View)]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        ViewBag.Sections = (await _sections.GetAllAsync(ct)).ToDictionary(x => x.SectionId, x => x.SectionCode);
        return View(await _schedules.GetAllAsync(ct));
    }

    [HttpGet, Authorize(Policy = CourseSectionPermissions.Manage)]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        await LoadSectionsAsync(ct);
        return View(new ManageClassScheduleRequest());
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = CourseSectionPermissions.Manage)]
    public async Task<IActionResult> Create(ManageClassScheduleRequest request, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            try
            {
                await _schedules.CreateAsync(request, ct);
                TempData["SuccessMessage"] = "Class schedule created successfully.";
                return RedirectToAction(nameof(Index));
            }
            catch (ValidationException ex) { ModelState.AddModelError(string.Empty, ex.Message); }
        }
        await LoadSectionsAsync(ct);
        return View(request);
    }

    [HttpGet, Authorize(Policy = CourseSectionPermissions.Manage)]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var request = await _schedules.GetForEditAsync(id, ct);
        if (request is null) return NotFound();
        await LoadSectionsAsync(ct);
        return View(request);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = CourseSectionPermissions.Manage)]
    public async Task<IActionResult> Edit(int id, ManageClassScheduleRequest request, CancellationToken ct)
    {
        if (id <= 0 || id != request.ScheduleId) return BadRequest();
        if (ModelState.IsValid)
        {
            try
            {
                if (!await _schedules.UpdateAsync(request, ct)) return NotFound();
                TempData["SuccessMessage"] = "Class schedule updated successfully.";
                return RedirectToAction(nameof(Index));
            }
            catch (ValidationException ex) { ModelState.AddModelError(string.Empty, ex.Message); }
        }
        await LoadSectionsAsync(ct);
        return View(request);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = CourseSectionPermissions.Manage)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        if (id <= 0) return BadRequest();
        try
        {
            if (!await _schedules.DeleteAsync(id, ct)) return NotFound();
            TempData["SuccessMessage"] = "Class schedule deleted.";
        }
        catch (ValidationException ex) { TempData["ErrorMessage"] = ex.Message; }
        return RedirectToAction(nameof(Index));
    }

    private async Task LoadSectionsAsync(CancellationToken ct)
    {
        ViewBag.SectionOptions = (await _sections.GetAllAsync(ct))
            .OrderBy(x => x.SectionCode)
            .Select(x => new SelectListItem(x.SectionCode, x.SectionId.ToString()))
            .ToList();
    }
}
