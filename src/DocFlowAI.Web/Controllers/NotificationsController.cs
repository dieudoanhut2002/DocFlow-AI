using DocFlowAI.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocFlowAI.Web.Controllers;

[Authorize]
public sealed class NotificationsController(INotificationService notificationService) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(bool unreadOnly = false, CancellationToken ct = default)
    {
        var items = await notificationService.GetMyNotificationsAsync(unreadOnly, 100, ct);
        ViewBag.UnreadOnly = unreadOnly;
        return View(items);
    }

    [HttpGet]
    public async Task<IActionResult> UnreadCount(CancellationToken ct)
    {
        var count = await notificationService.GetUnreadCountAsync(ct);
        return Json(new { count });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkRead(Guid id, CancellationToken ct)
    {
        await notificationService.MarkAsReadAsync(id, ct);
        return RedirectToAction("Index");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllRead(CancellationToken ct)
    {
        await notificationService.MarkAllAsReadAsync(ct);
        TempData["Success"] = "Đã đánh dấu tất cả thông báo là đã đọc.";
        return RedirectToAction("Index");
    }
}
