using Microsoft.AspNetCore.Mvc;
using VIER.Models;
using VIER.Services;

namespace VIER.Controllers;

public sealed class RoomsController(HotelService hotel) : HotelController
{
    public async Task<IActionResult> Index(string floor = "all", string type = "all", string status = "all") => View(new RoomsPage(await hotel.Rooms(), await hotel.Reservations(), floor, type, status));
    public async Task<IActionResult> Details(int id)
    {
        var room = (await hotel.Rooms()).SingleOrDefault(x => x.Id == id);
        if (room is null) return NotFound();
        var stays = (await hotel.Reservations()).Where(x => x.RoomId == id).ToList();
        return View("~/Views/Room/Details.cshtml", new RoomDetailPage(room, stays));
    }

    // Inventory owns the room forms, validation and rates on the linked room type.
    [HttpGet] public IActionResult Create() => RedirectToAction("Create", "Room");
    [HttpGet] public IActionResult Edit(int id) => RedirectToAction("Edit", "Room", new { id });

    [HttpPost]
    public Task<IActionResult> Status(int id, OperationalStatus? status) => Act(async () =>
    {
        if (status is null) throw new BusinessRuleException("Choose a valid room status.");
        await hotel.ChangeRoomStatus(id, status.Value, Actor);
    }, "Room status updated.", "Details", "Rooms", id);
}
