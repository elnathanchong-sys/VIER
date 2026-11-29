using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VierHotel.Web.Models;
using VierHotel.Web.Services;
using VierHotel.Web.ViewModels;

namespace VierHotel.Web.Controllers;

public sealed class RoomsController(HotelService hotel) : HotelController
{
    public async Task<IActionResult> Index(string floor = "all", string type = "all", string status = "all") => View(new RoomsPage(await hotel.Rooms(), await hotel.Reservations(), floor, type, status));
    public async Task<IActionResult> Details(int id)
    {
        var room = (await hotel.Rooms()).SingleOrDefault(x => x.Id == id); return room is null ? NotFound() : View(new RoomDetailPage(room, (await hotel.Reservations()).Where(x => x.RoomId == id).ToList()));
    }
    [HttpGet] public IActionResult Create() => View("Form", new RoomForm());
    [HttpGet] public async Task<IActionResult> Edit(int id)
    {
        var room = (await hotel.Rooms()).SingleOrDefault(x => x.Id == id); return room is null ? NotFound() : View("Form", new RoomForm { Id = room.Id, Version = room.Version, Number = room.Number, Floor = room.Floor, Type = room.Type, Capacity = room.Capacity, NightlyRate = room.NightlyRateCents / 100m, IsActive = room.IsActive });
    }
    [HttpPost] public async Task<IActionResult> Save(RoomForm form)
    {
        if (!ModelState.IsValid) return View("Form", form);
        try { var room = await hotel.SaveRoom(form, Actor); TempData["Success"] = "Room saved. Existing reservation rates are retained."; return RedirectToAction(nameof(Details), new { id = room.Id }); }
        catch (Exception error) when (error is BusinessRuleException or DbUpdateConcurrencyException) { AddError(error); return View("Form", form); }
    }
    [HttpPost] public Task<IActionResult> Status(int id, OperationalStatus status) => Act(async () => { await hotel.ChangeRoomStatus(id, status, Actor); }, "Room status updated.", "Details", "Rooms", id);
}
