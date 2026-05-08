using PzServerManager.Core.Models.Enums;

namespace PzServerManager.Core.Services.Abstractions;

public interface IModCategoryService
{
    ModCategory InferCategory(string localDirectoryPath);
}
