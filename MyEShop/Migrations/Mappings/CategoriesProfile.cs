using AutoMapper;
using MyEShop.Models.Entities;
using MyEShop.Models.ViewModel.ListProduct;

namespace MyEShop.Migrations.Mappings
{
    public class CategoriesProfile : Profile
    {
        public CategoriesProfile()
        {
            CreateMap<Product, DetailsViewModel>()
                .ForMember(d => d.Product, opt => opt.MapFrom(s => s))
                .ForMember(d => d.Price, opt => opt.MapFrom(s => s.Item!.Price))
                .ForMember(d => d.QuantityInStock, opt => opt.MapFrom(s => s.Item!.QuantityInStock))
                .ForMember(d => d.Categories, opt => opt.MapFrom(s =>
                    s.CategoryToProduct!.Select(cp => cp.Category).ToList()));
        }
    }
}
