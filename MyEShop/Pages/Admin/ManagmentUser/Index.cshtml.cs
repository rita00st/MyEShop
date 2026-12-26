using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using MyEShop.Models.DatabaseContext;
using MyEShop.Models.Entities;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static Microsoft.EntityFrameworkCore.DbLoggerCategory;

namespace MyEShop.Pages.Admin.ManagmentUser
{
    public class IndexModel : PageModel
    {
        private readonly MyEshopContext _context;

        public IndexModel(MyEshopContext context)
        {
            _context = context;
        }

        public IList<User> Users { get; set; } = new List<User>();

        // آمار
        public int TotalUsers { get; set; }
        public int AdminCount { get; set; }
        public int NormalUserCount { get; set; }
        public int TodayRegistrations { get; set; }


        public int CurrentPage { get; set; } = 1;
        public int PageSize { get; set; } = 10;
        public int TotalPages { get; set; }


        public async Task OnGetAsync(int pageNumber = 1)
        {
            await LoadUsersAsync();

            CurrentPage = Math.Max(1, pageNumber);
            // ۱. محاسبه آمار کلی بر اساس تمام کاربران (نه فقط صفحه فعلی)
            //TotalUsers = await _context.users.CountAsync();
            //AdminCount = await _context.users.CountAsync(u => u.IsAdmin);
            //NormalUserCount = TotalUsers - AdminCount;
            //TodayRegistrations = await _context.users.CountAsync(u => u.RejesterDate.Date == DateTime.Today);

            // ۲. محاسبه تعداد کل صفحات
            TotalPages = Math.Max(1, (int)Math.Ceiling(TotalUsers / (double)PageSize));

            // ۳. واکشی فقط کاربران صفحه فعلی با Skip و Take
            Users = await _context.users
                .AsNoTracking()
                .OrderByDescending(u => u.Id)
                .Skip((CurrentPage - 1) * PageSize)
                .Take(PageSize)
                .ToListAsync();

        }

        // بارگذاری لیست
        private async Task LoadUsersAsync()
        {
            //Users = await _context.users
            //    .AsNoTracking()
            //    .OrderByDescending(u => u.Id)
            //    .Skip((CurrentPage - 1) * PageSize)
            //    .Take(PageSize)
            //    .ToListAsync();

            TotalUsers = await _context.users.CountAsync();
            AdminCount = await _context.users.CountAsync(u => u.IsAdmin);
            NormalUserCount = TotalUsers - AdminCount;
            TodayRegistrations = await _context.users.CountAsync(u => u.RejesterDate.Date == DateTime.Today);
        }
        //صفحه بندی
        public string BuildPageUrl(int page)
        {
            page = Math.Clamp(page, 1, TotalPages);
            return $"/Admin/ManagmentUser?pageNumber={page}";
        }

        // ✅ حذف دسته‌بندی
        public async Task<IActionResult> OnPostDeleteUserAsync(int id)
        {
            var user = await _context.users.FindAsync(id);

            if (user == null)
            {
                TempData["Error"] = "کاربر مورد نظر یافت نشد";
                return RedirectToPage("Index");
            }

            try
            {

                if (user != null)
                {
                    _context.users.Remove(user);
                    await _context.SaveChangesAsync();
                }

                TempData["Success"] = $"دسته‌بندی «{user.Name}» با موفقیت حذف شد";
            }
            catch (System.Exception)
            {
                TempData["Error"] = "خطا در حذف کاربر. لطفاً دوباره تلاش کنید.";
            }

            return RedirectToPage("Index");
        }

       

        
    }
}