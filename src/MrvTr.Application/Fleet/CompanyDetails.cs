using Microsoft.EntityFrameworkCore;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Application.Fleet;

/// <summary>
/// Gemi › Company sekmesi (H28): kapsamı üstlenen şirketin künyesi. Önce şirket hesabının Config › Companies kaydı
/// (aynı ad), yoksa kayıtlı kurumun kendi bilgileri. Gemiyi gören doğrulayıcı da aynı bilgiyi görür.
/// </summary>
public static class CompanyDetails
{
    public record Details(string? Nature, string? Number, string? Address, string? City, string? Country,
        string? PrincipalPlaceOfBusiness, string? Registration, string? Contact);

    public static async Task<Dictionary<(Guid, string), Details>> LoadAsync(MrvTrDbContext db, IEnumerable<(Guid CompanyId, string Name)> holders)
    {
        var keys = holders.Distinct().ToList();
        var ids = keys.Select(k => k.CompanyId).Distinct().ToList();
        var configs = await db.ConfigCompanies.Where(c => ids.Contains(c.AccountId)).ToListAsync();
        var orgs = await db.Organizations.Where(o => ids.Contains(o.Id)).ToDictionaryAsync(o => o.Id);
        var result = new Dictionary<(Guid, string), Details>();
        foreach (var (id, name) in keys)
        {
            var c = configs.FirstOrDefault(x => x.AccountId == id && string.Equals(x.Name.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase));
            if (c is not null)
                result[(id, name)] = new(c.Nature, c.Number, c.Address, c.City, c.Country, c.PrincipalPlaceOfBusiness, c.Registration, c.ContactJson);
            else if (orgs.TryGetValue(id, out var o))
                result[(id, name)] = new(null, o.ImoCompanyNumber, o.Address, o.City, o.Country, o.PrincipalPlaceOfBusiness, o.Country, null);
        }
        return result;
    }
}
