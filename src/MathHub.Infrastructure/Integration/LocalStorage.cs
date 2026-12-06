using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
namespace MathHub.Infrastructure.Integration;
// Operator configuration; never derived from an HTTP request or uploaded filename.
public static class LocalStorage
{
 public static string Root(IHostEnvironment env, IConfiguration config)
 {
  var configured=config["LocalStorage:Root"];
  if(!string.IsNullOrWhiteSpace(configured)) return Path.GetFullPath(configured);
  var root=new DirectoryInfo(env.ContentRootPath);
  while(root.Parent != null && !File.Exists(Path.Combine(root.FullName,"MathHub.sln")))root=root.Parent;
  return Path.Combine(root.FullName,".local");
 }
}
