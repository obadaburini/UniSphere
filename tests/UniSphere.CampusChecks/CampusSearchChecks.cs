using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using UniSphere.Data;
using UniSphere.Models;
using UniSphere.Services;

internal static class CampusSearchChecks
{
    public static async Task<IReadOnlyList<CampusDestination>> RunAsync(string output, Action<bool,string> check)
    {
        var config = new ConfigurationBuilder().SetBasePath(Path.GetFullPath("UniSphere"))
            .AddJsonFile("appsettings.json").AddJsonFile("appsettings.Development.json", optional:true)
            .AddUserSecrets<ApplicationUser>(optional:true).AddEnvironmentVariables().Build();
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(config.GetConnectionString("DefaultConnection")).Options);
        var directory = new CampusDirectory(db);
        var all = await directory.PhysicalAsync(default);
        check(all.Count > 0,"Read current campus catalog without seeding or database writes");
        var khwarizmi = all.Single(b=>b.FacilityKey=="khwarizmi");
        var cases = new[] { "خوار", "صيد", "khwarizmi", " خُـوَار ", "الامن", "أمن", "إعلام", "رياضة", "رياضه", "د", "central", "__no_match__", "" };
        var expected = new Dictionary<string,string[]>();
        foreach(var query in cases) {
            var result = await directory.SearchAllAsync(query,null,default);
            expected[query]=result.Select(b=>b.Key).ToArray();
            check(result.Select(b=>b.Key).Distinct().Count()==result.Count,"No duplicate destinations: "+query);
            var ranks=result.Select(b=>CampusSearch.Rank(b.SearchData,query)).ToArray();
            check(ranks.SequenceEqual(ranks.Order()),"Name prefixes precede contained names and related matches: "+query);
            if(query is "خوار" or "صيد" or "khwarizmi" or " خُـوَار " or "د")
                check(result.Any(b=>b.Key==khwarizmi.Key),"Existing Khwarizmi found by partial name/faculty/code: "+query);
        }
        check(expected["__no_match__"].Length==0,"Unmatched text returns no locations");
        check(expected[""].Length==all.Count,"Empty text restores the entire active catalog");
        check(expected["رياضة"].SequenceEqual(expected["رياضه"]),"Arabic ta marbuta and ha are equivalent in search only");
        check(CampusSearch.Normalize("أ إ آ ا") == "ا ا ا ا","All requested alef variants normalize equally");
        check(CampusSearch.Normalize("  خُـوَار   زمي ") == "خوار زمي","Diacritics, tatweel and extra spaces normalize");
        var filtered=await directory.SearchAllAsync("",khwarizmi.Category,default);
        check(filtered.All(b=>b.Category==khwarizmi.Category),"Category filtering is preserved");
        check((await directory.SearchAllAsync("خوار","No such category",default)).Count==0,"Search cannot escape a category filter");
        check((await directory.SearchAsync("",null,1,10,default)).Count==Math.Min(10,all.Count),"Suggestions retain their result limit");
        check((await directory.SearchAllAsync(new string('x',151),null,default)).Count==0,"Search length remains bounded");
        var jsonOptions=new JsonSerializerOptions(JsonSerializerDefaults.Web);
        await File.WriteAllTextAsync(Path.Combine(output,"campus-search-expected.json"),JsonSerializer.Serialize(new {expected,category=khwarizmi.Category,filteredKeys=filtered.Select(b=>b.Key),khwarizmiKey=khwarizmi.Key},jsonOptions));
        return all;
    }
}
