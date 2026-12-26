using NUnit.Framework;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace OneCity.Core.Tests
{
    public class OneCityInfoTests
    {
        [Test]
        public void Version_MatchesPackageJson()
        {
            PackageInfo package = PackageInfo.FindForAssembly(typeof(OneCityInfo).Assembly);

            Assert.That(package, Is.Not.Null, "OneCity Core is not loaded as a package. Check that it is inside the Packages folder.");
            Assert.That(OneCityInfo.Version, Is.EqualTo(package.version), "Update OneCityInfo.Version and package.json together.");
        }
    }
}
