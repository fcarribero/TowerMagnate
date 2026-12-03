using NUnit.Framework;
using TowerMagnate.Client.Core;

namespace TowerMagnate.Client.Tests.EditMode
{
    public sealed class LookUploadTests
    {
        [Test]
        public void SameGenerationUploadsOnlyTheAppendedLooks()
        {
            Assert.AreEqual(40, LookUpload.FirstToUpload(3, 40, 3, 55, false));
            // Nothing new: the first index is the count, so nothing goes up.
            Assert.AreEqual(55, LookUpload.FirstToUpload(3, 55, 3, 55, false));
        }

        [Test]
        public void NewGenerationUploadsEverything()
        {
            // A reset table can be shorter or longer than what is on the GPU.
            Assert.AreEqual(0, LookUpload.FirstToUpload(3, 40, 4, 12, false));
            Assert.AreEqual(0, LookUpload.FirstToUpload(3, 40, 4, 80, false));
            // The first frame: nothing uploaded yet.
            Assert.AreEqual(0, LookUpload.FirstToUpload(-1, 0, 0, 10, false));
        }

        [Test]
        public void NewBufferUploadsEverything()
        {
            Assert.AreEqual(0, LookUpload.FirstToUpload(3, 256, 3, 300, true));
        }
    }
}
