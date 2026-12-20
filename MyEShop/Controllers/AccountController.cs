using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.Web.CodeGenerators.Mvc.Templates.BlazorIdentity.Pages;
using MyEShop.Models.DatabaseContext;
using MyEShop.Models.Entities;
using MyEShop.Models.Services.Interface;
using MyEShop.Models.ViewModel;
using System.Security.Claims;
using System.Threading.Tasks;
using BCrypt.Net;

namespace MyEShop.Controllers
{
    public class AccountController : Controller
    {
        private readonly MyEshopContext _context;
        private IUserService _service;
        public AccountController(IUserService service, MyEshopContext context)
        {
            _service = service;
            _context = context;
        }

        #region Rejester
        public IActionResult Rejester()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Rejester(RejesterViewModel rejesterVM)
        {
            if (ModelState.IsValid)
            {
                //if (_service.IsExistUserByEmail(rejesterVM.Email.ToLower()))
                //{
                //    ModelState.AddModelError("Email", "ایمیل وارد شده تکراری است");
                //    return View(rejesterVM);
                //}

                User user = new User()
                {
                    Name= rejesterVM.Name,
                    Email = rejesterVM.Email,
                    IsAdmin = false,
                    RejesterDate = DateTime.Now,
                    //Password = rejesterVM.Password,
                    Password = BCrypt.Net.BCrypt.HashPassword(rejesterVM.Password, workFactor: 12)
                };
                _service.AddUser(user);
                return View("SuccsessRejester", rejesterVM);
            }
            return View(rejesterVM);
        }


        public IActionResult VerifyEmail(string email)
        {
            if (_service.IsExistUserByEmail(email.ToLower()))
            {
                //ModelState.AddModelError("Email", "ایمیل وارد شده تکراری است");
                return Json($"ایمیل {email} تکراری است");
            }
            return Json(true);
        }
        #endregion

        #region Login
        public IActionResult Login()
        {
            return View();
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel loginVM)
        {
            if (ModelState.IsValid)
            {
                var user = _service.GetUserForLogin(loginVM.Email, loginVM.Password);

                if (user == null)
                {
                    ModelState.AddModelError("Email", "اطلاعات وارد شده صحیح نیست");
                    return View(loginVM);
                }

                var claims = new List<Claim>
                {
                new Claim(type: ClaimTypes.NameIdentifier, value: user.Id.ToString()),
                new Claim(type: ClaimTypes.Name, value: user.Email),
                 new Claim("IsAdmin", user.IsAdmin.ToString()),

                };

                var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);

                var principal = new ClaimsPrincipal(identity);

                var properties = new AuthenticationProperties
                {
                    IsPersistent = loginVM.RememberMe
                };

                await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,principal, properties);
                return RedirectToAction("Index","Home");
            }

            return View(loginVM);
        }

        #endregion

        [Authorize] // نیاز به احراز هویت
        public IActionResult Profile()
        {
            var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userIdClaim)) return RedirectToAction("Login");

            var userId = int.Parse(userIdClaim);
            var user = _context.users.Find(userId);

            if (user == null) return NotFound();

            var model = new ProfileViewModel
            {
                Name = user.Name,
                Email = user.Email,
                RejesterDate = user.RejesterDate,
                IsAdmin = user.IsAdmin
            };

            return View(model);
        }

        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction(nameof(Login));
        }
    }
}
