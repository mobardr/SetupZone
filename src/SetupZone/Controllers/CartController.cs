using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SetupZone.Models;
using SetupZone.Services;
using SetupZone.ViewModels;

namespace SetupZone.Controllers;

[Authorize(Roles = ShopRoles.Customer)]
[RequireHttps]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class CartController(CartService carts, CheckoutService checkout, UserManager<ApplicationUser> users) : Controller
{
    // Ownership always comes from the authenticated Identity cookie.
    private string CustomerId => users.GetUserId(User)!;

    [HttpGet]
    public async Task<IActionResult> Index() => View(await carts.ReadAsync(CustomerId));

    [HttpPost]
    public Task<IActionResult> Add([FromRoute] int id, [FromForm] int quantity = 1) =>
        ChangeAsync(id, quantity, add: true);

    [HttpPost]
    public Task<IActionResult> Update([FromRoute] int id, [FromForm] int quantity, [FromForm] bool review) =>
        ChangeAsync(id, quantity, add: false, review);

    private async Task<IActionResult> ChangeAsync(int id, int quantity, bool add, bool review = false)
    {
        var error = ModelState.IsValid
            ? await carts.ChangeAsync(CustomerId, id, quantity, add)
            : "Enter a valid product and a whole number of items.";
        if (error is not null) TempData["CartError"] = error;
        else TempData["CartSuccess"] = add ? "Added to your cart." : "Quantity updated.";
        if (review && error is null) return RedirectToAction(nameof(Checkout));
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Remove([FromRoute] int id)
    {
        if (await carts.RemoveAsync(CustomerId, id) == 0)
            TempData["CartError"] = "This product is not in your cart.";
        else
            TempData["CartSuccess"] = "Item removed.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Clear()
    {
        await carts.ClearAsync(CustomerId);
        TempData["CartSuccess"] = "Your cart has been cleared.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Checkout()
    {
        var model = await carts.ReadAsync(CustomerId);
        if (model.CanCheckout) return Review(model);

        TempData["CartError"] = model.Lines.Count == 0
            ? "Add a product before proceeding to checkout."
            : "Some items are unavailable in the requested quantity. Review your cart to continue.";
        return RedirectToAction(nameof(Index));
    }

    // The details form shares its quantity input between Add and Buy Now.
    [HttpPost, ActionName(nameof(BuyNow))]
    public IActionResult SelectQuantity([FromRoute] int id, [FromForm] int quantity) =>
        RedirectToAction(nameof(BuyNow), new { id, quantity = ModelState.IsValid ? quantity : 0 });

    [HttpGet]
    public async Task<IActionResult> BuyNow([FromRoute] int id, [FromQuery] int quantity = 1)
    {
        var offer = await carts.FindOfferAsync(id);
        if (offer is null)
        {
            TempData["CartError"] = "This product is no longer available.";
            return RedirectToAction("Index", "Products");
        }
        if (!ModelState.IsValid || quantity < 1 || quantity > offer.Product.StockQuantity)
        {
            TempData["CartError"] = offer.Product.StockQuantity == 0
                ? "This product is out of stock."
                : $"Choose a whole number between 1 and {offer.Product.StockQuantity}.";
            return RedirectToAction("Details", "Products", new { id });
        }

        return Review(new CartViewModel
        {
            IsBuyNow = true,
            Lines = [new CartLine(id, quantity, offer)]
        });
    }

    private IActionResult Review(CartViewModel model)
    {
        var review = checkout.CreateReview(model, CustomerId);
        // Keep the same ID on refresh of an identical review. Only a short key goes in TempData.
        var selection = JsonSerializer.SerializeToUtf8Bytes(new { review.CustomerId, review.IsBuyNow, review.Lines });
        var key = Convert.ToHexString(SHA256.HashData(selection));
        if (TempData.Peek("ReviewKey") as string == key &&
            Guid.TryParse(TempData.Peek("CheckoutId")?.ToString(), out var previousId))
            review = review with { CheckoutId = previousId };

        TempData["ReviewKey"] = key;
        TempData["CheckoutId"] = review.CheckoutId.ToString();
        model.Payment = checkout.Protect(review);
        return View("Preview", model);
    }

    [HttpPost]
    public async Task<IActionResult> Confirm([FromForm] PaymentForm form)
    {
        if (form.CheckoutId == Guid.Empty || string.IsNullOrEmpty(form.Review) || form.Outcome is not ("Success" or "Failure"))
            return BadRequest("Choose a simulation result and submit a valid checkout review.");
        var review = checkout.ReadReview(form, CustomerId);
        if (review is null) return BadRequest("Invalid checkout review. Please open checkout again.");

        if (!ModelState.IsValid)
            return await RedisplayAsync(review);

        var response = await checkout.ConfirmAsync(review, form);
        if (TempData.Peek("CheckoutId")?.ToString() == review.CheckoutId.ToString())
        {
            TempData.Remove("ReviewKey");
            TempData.Remove("CheckoutId");
        }

        var line = review.Lines[0];
        switch (response.Result)
        {
            case PaymentResult.Paid:
                return RedirectToAction("Success", "Orders", new { id = response.OrderId });
            case PaymentResult.Declined:
                return RedirectToAction(nameof(Failure), review.IsBuyNow
                    ? new { id = line.ProductId, quantity = line.Quantity } : null);
            case PaymentResult.PriceChanged:
                ModelState.AddModelError("", "A price or discount changed. Review the updated total and confirm again.");
                return await RedisplayAsync(review);
            case PaymentResult.CartChanged:
                TempData["CartError"] = "Your cart changed. Review your quantities before confirming again.";
                break;
            case PaymentResult.Unavailable:
                TempData["CartError"] = "A product is no longer available in the requested quantity. No payment was taken.";
                break;
            default:
                TempData["CartError"] = "Checkout could not finish. Review your items and try again.";
                break;
        }
        return review.IsBuyNow ? RedirectToAction("Index", "Products") : RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> RedisplayAsync(CheckoutReview review)
    {
        var line = review.Lines[0];
        var model = review.IsBuyNow
            ? new CartViewModel { IsBuyNow = true, Lines = [new(line.ProductId, line.Quantity, await carts.FindOfferAsync(line.ProductId))] }
            : await carts.ReadAsync(CustomerId);
        if (model.CanCheckout) return Review(model);
        TempData["CartError"] = "Availability changed. Review the items before trying again.";
        return review.IsBuyNow ? RedirectToAction("Index", "Products") : RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public IActionResult Failure(int? id, int quantity = 1)
    {
        var retry = id.HasValue ? Url.Action(nameof(BuyNow), new { id, quantity }) : Url.Action(nameof(Checkout));
        return View(model: retry);
    }
}
