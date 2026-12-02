using Microsoft.AspNetCore.Mvc;
using OrangeHRM.Core.Security;
using OrangeHRM.Core.Services;
using OrangeHRM.Entities;

namespace OrangeHRM.Api.Controllers;

/// <summary>PIM → Configuration: Custom Fields dan Data Import (CSV).</summary>
[ApiController]
[Route("api/pim")]
public class PimConfigController(ICustomFieldService customFields, IEmployeeImportService importer) : ControllerBase
{
    [HttpGet("custom-fields"), RequireScreen("listCustomFields")]
    public Task<List<CustomField>> GetCustomFields(CancellationToken ct) => customFields.GetAllAsync(ct);

    /// <summary>FieldNum = 0 untuk tambah.</summary>
    [HttpPost("custom-fields"), RequireScreen("saveCustomFields")]
    public Task<CustomField> SaveCustomField(CustomField input, CancellationToken ct) => customFields.SaveAsync(input, ct);

    [HttpDelete("custom-fields/{fieldNum:int}"), RequireScreen(ScreenAccess.Delete, "listCustomFields")]
    public async Task<IActionResult> DeleteCustomField(int fieldNum, CancellationToken ct) =>
        await customFields.DeleteAsync(fieldNum, ct) ? NoContent() : NotFound();

    [HttpGet("import/template"), RequireScreen("pimCsvImport")]
    public IActionResult Template() => File(System.Text.Encoding.UTF8.GetBytes(importer.Template), "text/csv", "importData.csv");

    [HttpPost("import"), RequireScreen("pimCsvImport"), RequestSizeLimit(5 * 1024 * 1024)]
    public async Task<ActionResult<ImportResult>> Import(IFormFile file, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        return await importer.ImportAsync(stream, ct);
    }
}
