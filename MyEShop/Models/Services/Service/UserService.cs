using BCrypt.Net;
using Microsoft.AspNetCore.Http.HttpResults;
using MyEShop.Models.DatabaseContext;
using MyEShop.Models.Entities;
using MyEShop.Models.Services.Interface;


namespace MyEShop.Models.Services.Service
{
    public class UserService : IUserService
    {
        private MyEshopContext _context;
        public UserService(MyEshopContext context)
        {
            _context = context;
        }

        public void AddUser(User user)
        {
            _context.Add(user);
            _context.SaveChanges();
        }

        public User GetUserForLogin(string email, string password)
        {
            //var user = _context.users.SingleOrDefault(u=>u.Email ==  email && u.Password==password);
            var user = _context.users.SingleOrDefault(u => u.Email == email);
            if (user == null) return null;

            bool isPasswordValid = false;

            try
            {
                // بررسی رمز با BCrypt
                isPasswordValid = BCrypt.Net.BCrypt.Verify(password, user.Password);
            }
            catch (SaltParseException)
            {
                // اگر رمز در دیتابیس BCrypt نبود (رمز قدیمی/ساده)
                isPasswordValid = false;
            }

            // پشتیبانی موقت از رمزهای قدیمی + ارتقای خودکار به BCrypt
            if (!isPasswordValid && user.Password == password)
            {
                isPasswordValid = true;
                user.Password = BCrypt.Net.BCrypt.HashPassword(password, workFactor: 12);
                _context.users.Update(user);
                _context.SaveChanges();
            }

            //if (!isPasswordValid)
            //    return null;

            return isPasswordValid ? user : null;
            //return user;
        }

        public bool IsExistUserByEmail(string email)
        {
            return _context.users.Any(u => u.Email == email);
        }
    }
}
