using AutoMapper;
using AutoMapper.QueryableExtensions;
using Dto.Payment;           
using Dto.Response.Payment;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Identity.Client;
using MyEShop.Models;
using MyEShop.Models.DatabaseContext;
using MyEShop.Models.DTO;
using MyEShop.Models.Entities;
using MyEShop.Models.Services.Interface;
using MyEShop.Models.ViewModel.Cart;
using MyEShop.Models.ViewModel.ListProduct;
using MyEShop.Pages.Admin;
using MyEShop.Services;
using Parbad;
using Parbad.AspNetCore;
using Parbad.Gateway.ZarinPal;
using System.Diagnostics;
using System.Net;
using System.Security.Claims;
using System.Threading.Tasks;
using Zarinpal.AspNetCore.DTOs;
using Zarinpal.AspNetCore.Extensions;
using Zarinpal.AspNetCore.Interfaces;
using ZarinPal.Class;


namespace MyEShop.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly MyEshopContext _context;
        private readonly IMapper _mapper;
        private readonly IConfiguration _configuration;
        private readonly IImageService _imageService;
        private readonly IOnlinePayment _onlinePayment;

        public HomeController(ILogger<HomeController> logger, MyEshopContext context, IMapper mapper,
            IConfiguration configuration,  IImageService imageService, IOnlinePayment onlinePayment)
        {
            _logger = logger;
            _context = context;
            _mapper = mapper;
            _configuration = configuration;
            _imageService = imageService;
            _onlinePayment = onlinePayment;
        }

        public async Task<IActionResult> Index()
        {
            var products = await _context.products.AsNoTracking().Include(x=>x.Item).ToListAsync();

            //var Products = new List<ProductViewModel>();


            //Products = await _context.products
            //    .Include(p => p.Item)
            //    .Select(p => new ProductViewModel
            //{
            //    Id = p.Id,
            //    Name = p.Name,
            //    Description = p.Description,
            //    Price = p.Item.Price ,
            //    QuntityInStack = p.Item.QuantityInStock,
            //    ImagePath = GetImagePath(p.Id,_webHostEnvironment),
            //    ItemId = p.ItemId
            //}).ToListAsync();

            //foreach (var product in products)
            //{
            //    product.ImagePath = _imageService.GetImagePath(product.Id);
            //}

            return View(products);
        }

        [Route("ContactUs")]
        public IActionResult ContactUs()
        {
            return View();
        }

        [Route("AboutUs")]
        public IActionResult AboutUs()
        {
            return View();
        }

        public async Task<IActionResult> Details(int id)
        {
            if (id == 0) return NotFound();

            var productVM = await _context.products
                .Where(p => p.Id == id)
                .AsNoTracking()
                .ProjectTo<DetailsViewModel>(_mapper.ConfigurationProvider)
                .FirstOrDefaultAsync();

            if(productVM == null)
                return NotFound();

            // 👇 اضافه شود: گرفتن نظرات تأییدشده این محصول
            ViewBag.Comments = await _context.Comments
                .Include(c => c.User)
                .Where(c => c.ProductId == id && c.IsApproved)
                .OrderByDescending(c => c.CreatedDate)
                .AsNoTracking()
                .ToListAsync();

            return View(productVM);
        }

        public async Task<IActionResult> Categories()
        {
            var categories = await _context.Categories
                .Include(c => c.CategoryToProduct)
                .OrderBy(c => c.Name)
                .ToListAsync();

            // آمار
            ViewBag.TotalCategories = categories.Count;
            ViewBag.TotalProducts = await _context.products.CountAsync();

            var mostPopular = categories
                .OrderByDescending(c => c.CategoryToProduct?.Count ?? 0)
                .FirstOrDefault();
            ViewBag.MostPopularCategory = mostPopular?.Name ?? "-";

            var newest = categories
                .OrderByDescending(c => c.Id)
                .FirstOrDefault();
            ViewBag.NewestCategory = newest?.Name ?? "-";

            return View(categories);
        }


        [Authorize]
        public async Task<IActionResult> AddToCard(int itemId)
        {
            if (itemId == 0) return NotFound();

            var product = await _context.products
                .Include(p => p.Item)
                .FirstOrDefaultAsync(p => p.ItemId == itemId);

            if (product == null)
            {
                TempData["Error"] = "محصول مورد نظر یافت نشد";
                return RedirectToAction(nameof(Index));
            }

            var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userIdClaim))
            {
                return RedirectToAction("Login", "Account");
            }

            var userId = int.Parse(userIdClaim);

            var order = await _context.orders
                .FirstOrDefaultAsync(o => o.UserId == userId && !o.Finaly);

            if (order != null)
            {
                var orderDetail = await _context.orderDetails
                    .FirstOrDefaultAsync(d => d.OrderId == order.OrderId && d.ProductId == product.Id);

                if (orderDetail != null)
                {
                    orderDetail.Count += 1;
                    _context.orderDetails.Update(orderDetail);
                }
                else
                {
                    var newOrderDetail = new OrderDetails()
                    {
                        OrderId = order.OrderId,
                        ProductId = product.Id,
                        Price = product.Item?.Price ?? 0,
                        Count = 1
                    };
                    await _context.orderDetails.AddAsync(newOrderDetail);
                }
            }
            else
            {
                var newOrder = new Order()
                {
                    UserId = userId,
                    CreateDate = DateTime.Now,
                    Finaly = false
                };

                await _context.orders.AddAsync(newOrder);
                await _context.SaveChangesAsync();

                var orderDetail = new OrderDetails()
                {
                    OrderId = newOrder.OrderId,
                    ProductId = product.Id,
                    Price = product.Item?.Price ?? 0,
                    Count = 1
                };
                await _context.orderDetails.AddAsync(orderDetail);
            }

            await _context.SaveChangesAsync();
            TempData["Success"] = "محصول به سبد خرید اضافه شد";

            return RedirectToAction(nameof(ShowCart));
        }

        public async Task<IActionResult> RemoveFromCart(int detailId)
        {
            var orderDetail = await _context.orderDetails.FindAsync(detailId);

            if (orderDetail != null)
            {
                _context.orderDetails.Remove(orderDetail);
                await _context.SaveChangesAsync();

                var order = await _context.orders
                    .Include(o => o.OrderDetails)
                    .FirstOrDefaultAsync(o => o.OrderId == orderDetail.OrderId);

                if (order != null && (order.OrderDetails == null || !order.OrderDetails.Any()))
                {
                    _context.orders.Remove(order);
                    await _context.SaveChangesAsync();
                }

                TempData["Success"] = "محصول از سبد خرید حذف شد";
            }

            return RedirectToAction(nameof(ShowCart));
        }

        public async Task<IActionResult> IncreaseFromCart(int detailId)
        {
            var orderDetail = await _context.orderDetails.FindAsync(detailId);

            if (orderDetail != null)
            {
                var product = await _context.products
                    .Include(p => p.Item)
                    .FirstOrDefaultAsync(p => p.Id == orderDetail.ProductId);

                if (product != null && product.Item != null && orderDetail.Count < product.Item.QuantityInStock)
                {
                    orderDetail.Count += 1;
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "تعداد محصول افزایش یافت";
                }
                else
                {
                    TempData["Error"] = "موجودی محصول کافی نیست";
                }
            }

            return RedirectToAction(nameof(ShowCart));
        }

        public async Task<IActionResult> DecreaseFromCart(int detailId)
        {
            var orderDetail = await _context.orderDetails.FindAsync(detailId);

            if (orderDetail != null)
            {
                if (orderDetail.Count > 1)
                {
                    orderDetail.Count -= 1;
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "تعداد محصول کاهش یافت";
                }
                else
                {
                    _context.orderDetails.Remove(orderDetail);
                    await _context.SaveChangesAsync();

                    var order = await _context.orders
                        .Include(o => o.OrderDetails)
                        .FirstOrDefaultAsync(o => o.OrderId == orderDetail.OrderId);

                    if (order != null && (order.OrderDetails == null || !order.OrderDetails.Any()))
                    {
                        _context.orders.Remove(order);
                        await _context.SaveChangesAsync();
                    }

                    TempData["Success"] = "محصول از سبد خرید حذف شد";
                }
            }

            return RedirectToAction(nameof(ShowCart));
        }

        [Authorize]
        public async Task<IActionResult> ShowCart()
        {
            var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userIdClaim))
            {
                return RedirectToAction("Login", "Account");
            }

            var userId = int.Parse(userIdClaim);

            var order = await _context.orders
                .Where(o => o.UserId == userId && !o.Finaly)
                .Include(o => o.OrderDetails)
                    .ThenInclude(od => od.Product)
                .FirstOrDefaultAsync();

            if (order == null || order.OrderDetails == null || !order.OrderDetails.Any())
            {
                ViewBag.EmptyCart = true;
                return View();
            }

            ViewBag.TotalPrice = order.OrderDetails.Sum(od => od.Count * od.Price);
            return View(order);
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }


        [Route("/Home/Error404")]
        public IActionResult Error404(int statusCode)
        {
            ViewBag.StatusCode = statusCode;
            return View("Error404");
        }
        

        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddComment(int productId, string text)
        {
            if (productId == 0)
                return NotFound();

            if (string.IsNullOrWhiteSpace(text))
            {
                TempData["CommentError"] = "متن نظر نمی‌تواند خالی باشد.";
                return RedirectToAction(nameof(Details), new { id = productId });
            }

            var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userIdClaim))
                return RedirectToAction("Login", "Account");

            var userId = int.Parse(userIdClaim);

            var comment = new Comment
            {
                ProductId = productId,
                UserId = userId,
                Text = text.Trim(),
                CreatedDate = DateTime.Now,
                IsApproved = true // اگر تأیید مدیر می‌خواهی، false بگذار
            };

            await _context.Comments.AddAsync(comment);
            await _context.SaveChangesAsync();

            TempData["CommentSuccess"] = "نظر شما با موفقیت ثبت شد.";
            return RedirectToAction(nameof(Details), new { id = productId });
        }





        [Authorize]
        [HttpGet] 
        public async Task<IActionResult> Pay()
        {
            var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userIdClaim))
                return RedirectToAction("Login", "Account");

            var userId = int.Parse(userIdClaim);

            // پیدا کردن سفارش پرداخت‌نشده کاربر
            var order = await _context.orders
                .Include(o => o.OrderDetails)
                .FirstOrDefaultAsync(o => o.UserId == userId && !o.Finaly);

            if (order == null || !order.OrderDetails.Any())
            {
                TempData["Error"] = "سبد خرید شما خالی است یا سفارشی برای پرداخت وجود ندارد.";
                return RedirectToAction("ShowCart");
            }

            // محاسبه مبلغ کل (تومان)
            long amount = (long)order.OrderDetails.Sum(od => od.Count * od.Price);

            // درخواست پرداخت با Parbad
            var result = await _onlinePayment.RequestAsync(invoice =>
            {
                invoice
                    .SetAmount(amount)
                    .SetCallbackUrl(Url.Action("VerifyPayment", "Home", null, Request.Scheme)!)
                    .UseAutoIncrementTrackingNumber()
                    .SetZarinPalData(
                        description: $"پرداخت سفارش #{order.OrderId}",
                        email: User.Identity?.Name ?? "customer@example.com",
                        mobile: "09120000000"
                    )
                    .UseZarinPal(); // یا موقتاً .UseParbadVirtual() برای تست آفلاین
            });

            if (!result.IsSucceed)
            {
                TempData["Error"] = "خطا در اتصال به درگاه: " + result.Message;
                return RedirectToAction("ShowCart");
            }

            // ذخیره شماره پیگیری در سفارش
            order.Authority = result.TrackingNumber.ToString();
            await _context.SaveChangesAsync();

            // انتقال به درگاه بانک
            return result.GatewayTransporter.TransportToGateway();
        }

        [HttpGet, HttpPost]
        public async Task<IActionResult> VerifyPayment()
        {
            var invoice = await _onlinePayment.FetchAsync();

            if (invoice.Status != PaymentFetchResultStatus.ReadyForVerifying)
            {
                TempData["Error"] = "پرداخت ناموفق بود یا لغو شد.";
                return RedirectToAction("ShowCart");
            }

            var verifyResult = await _onlinePayment.VerifyAsync(invoice);

            if (!verifyResult.IsSucceed)
            {
                TempData["Error"] = "تایید پرداخت ناموفق بود: " + verifyResult.Message;
                return RedirectToAction("ShowCart");
            }

            // پیدا کردن سفارش با شماره پیگیری + لود کردن جزئیات و محصولات برای نمایش در ویو
            var tracking = invoice.TrackingNumber.ToString();
            var order = await _context.orders
                .Include(o => o.OrderDetails)
                    .ThenInclude(od => od.Product)
                .FirstOrDefaultAsync(o => o.Authority == tracking);

            if (order != null)
            {
                order.Finaly = true;
                if (order.PaymentDate == null)
                    order.PaymentDate = DateTime.Now;

                await _context.SaveChangesAsync();
            }

            // کد رهگیری بانک برای نمایش در ویو
            ViewBag.RefId = verifyResult.TransactionCode;

            // 👇 مدل سفارش را به ویو پاس بده
            return View("PaymentSuccess", order);
        }


        //private string GetImagePath(int productId)
        //{
        //    string imagesFolder = Path.Combine(_webHostEnvironment.WebRootPath, "images");
        //    string[] supportedExtensions = { ".jpg", ".jpeg", ".png", ".gif", ".webp" };

        //    foreach (var ext in supportedExtensions)
        //    {
        //        string filePath = Path.Combine(imagesFolder, productId + ext);
        //        if (System.IO.File.Exists(filePath))
        //        {
        //            return $"/images/{productId}{ext}";
        //        }
        //    }
        //    return "/images/no-image.jpg";
        //}
    }
}