namespace MyEShop.Models.ViewModel
{
    public class ProfileViewModel
    {
        public string? Name { get; set; }
        public string Email { get; set; } = string.Empty;
        public DateTime RejesterDate { get; set; }
        public bool IsAdmin { get; set; }
    }
}
