using Tasko.Application.Inventory.Products.Commands.AddProductImage;
using Tasko.Application.Inventory.Products.Queries.LookupProducts;
using Tasko.Application.Inventory.StockCards.Queries.GetStockCardDetail;
using Tasko.Application.Sales.ChannelPrices.Commands.SaveChannelPrices;
using Tasko.Application.Sales.ChannelPrices.Queries.GetChannelPrices;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Tasko.Web.Endpoints;

public class Products : IEndpointGroup
{
    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.RequireAuthorization(nameof(RoleSets.InventoryRead));
        groupBuilder.MapGet(LookupProducts, "lookup");
        groupBuilder.MapGet(GetProductChannelPrices, "{productId:int}/channel-prices");
        groupBuilder.MapPut(SaveProductChannelPrices, "{productId:int}/channel-prices");
        groupBuilder.MapPost(AddProductImage, "{productId:int}/images");
        groupBuilder.MapPost(SetProductCover, "{productId:int}/images/{imageId:int}/cover");
    }

    public static async Task<Ok<IReadOnlyList<ProductLookupDto>>> LookupProducts(
        ISender sender,
        string? search,
        int? categoryId,
        ProductLookupKind? type)
    {
        return TypedResults.Ok(await sender.Send(new LookupProductsQuery(search, categoryId, type ?? ProductLookupKind.All)));
    }

    public static async Task<Ok<ChannelPriceListDto>> GetProductChannelPrices(ISender sender, int productId)
    {
        return TypedResults.Ok(await sender.Send(new GetChannelPricesQuery(productId)));
    }

    public static async Task<NoContent> SaveProductChannelPrices(ISender sender, int productId, SaveChannelPricesCommand command)
    {
        await sender.Send(command with { StockCardId = productId });
        return TypedResults.NoContent();
    }

    public static async Task<Results<Created<ProductImageDto>, BadRequest<ProblemDetails>>> AddProductImage(
        ISender sender,
        int productId,
        HttpRequest request,
        IWebHostEnvironment environment,
        CancellationToken cancellationToken)
    {
        string? imageUrl;
        var isCover = false;
        if (request.HasFormContentType)
        {
            var form = await request.ReadFormAsync(cancellationToken);
            isCover = bool.TryParse(form["isCover"], out var cover) && cover;
            var file = form.Files.GetFile("file");
            if (file is not null && file.Length > 0)
            {
                var saved = await SaveProductFileAsync(file, environment, cancellationToken);
                if (saved is null)
                {
                    return TypedResults.BadRequest(new ProblemDetails { Title = "Yalnızca jpg, png, webp veya gif görseller yüklenebilir." });
                }

                imageUrl = saved;
            }
            else
            {
                imageUrl = form["imageUrl"].ToString();
            }
        }
        else
        {
            var body = await request.ReadFromJsonAsync<AddProductImageCommand>(cancellationToken);
            imageUrl = body?.ImageUrl;
            isCover = body?.IsCover ?? false;
        }

        var created = await sender.Send(new AddProductImageCommand
        {
            ProductId = productId,
            ImageUrl = imageUrl ?? string.Empty,
            IsCover = isCover
        }, cancellationToken);
        return TypedResults.Created($"/api/products/{productId}/images/{created.Id}", created);
    }

    public static async Task<Ok<ProductImageDto>> SetProductCover(ISender sender, int productId, int imageId)
    {
        return TypedResults.Ok(await sender.Send(new SetProductCoverImageCommand(productId, imageId)));
    }

    private static async Task<string?> SaveProductFileAsync(IFormFile file, IWebHostEnvironment environment, CancellationToken cancellationToken)
    {
        if (file.Length > 5 * 1024 * 1024)
        {
            return null;
        }

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (extension is not ".jpg" and not ".jpeg" and not ".png" and not ".webp" and not ".gif")
        {
            return null;
        }

        await using var source = file.OpenReadStream();
        var header = new byte[12];
        var read = await source.ReadAsync(header.AsMemory(0, header.Length), cancellationToken);
        if (!LooksLikeImage(header.AsSpan(0, read), extension))
        {
            return null;
        }

        var root = environment.WebRootPath ?? Path.Combine(environment.ContentRootPath, "wwwroot");
        var folder = Path.Combine(root, "uploads", "products");
        Directory.CreateDirectory(folder);
        var name = $"{Guid.NewGuid():N}{extension}";
        var path = Path.Combine(folder, name);
        await using var target = File.Create(path);
        target.Write(header, 0, read);
        await source.CopyToAsync(target, cancellationToken);
        return $"/uploads/products/{name}";
    }

    private static bool LooksLikeImage(ReadOnlySpan<byte> header, string extension)
    {
        if (extension is ".jpg" or ".jpeg")
        {
            return header.Length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;
        }

        if (extension == ".png")
        {
            return header.Length >= 4 && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47;
        }

        if (extension == ".gif")
        {
            return header.Length >= 3 && header[0] == (byte)'G' && header[1] == (byte)'I' && header[2] == (byte)'F';
        }

        return header.Length >= 12
            && header[0] == (byte)'R' && header[1] == (byte)'I' && header[2] == (byte)'F' && header[3] == (byte)'F'
            && header[8] == (byte)'W' && header[9] == (byte)'E' && header[10] == (byte)'B' && header[11] == (byte)'P';
    }
}
