using NUnit.Framework;
using ResortIsland.Waves;

namespace ResortIsland.Tests
{
    public class NeedTextsTests
    {
        [Test]
        public void DisplayName_CapitalisesTheNeed()
        {
            Assert.AreEqual("Food", NeedTexts.DisplayName("food"));
        }

        [Test]
        public void DisplayName_WithoutAnId_IsEmpty()
        {
            Assert.AreEqual(string.Empty, NeedTexts.DisplayName(null));
            Assert.AreEqual(string.Empty, NeedTexts.DisplayName(string.Empty));
        }

        [Test]
        public void Toasts_NameTheNeed()
        {
            StringAssert.Contains("Food", NeedTexts.QueueGrowingToast("Food"));
            StringAssert.Contains("queue growing", NeedTexts.QueueGrowingToast("Food"));
            StringAssert.Contains("Food", NeedTexts.CatchingUpToast("Food"));
            StringAssert.Contains("catching up", NeedTexts.CatchingUpToast("Food"));
        }

        [Test]
        public void Warning_NamesTheNeed()
        {
            StringAssert.Contains("Food", NeedTexts.QueueWarning("Food"));
            StringAssert.Contains("Queue Growing", NeedTexts.QueueWarning("Food"));
        }

        [Test]
        public void GuestQuote_MentionsTheNeed()
        {
            StringAssert.Contains("food", NeedTexts.GuestQuote("Food"));
        }

        [Test]
        public void WorkerHelp_IsTheTextOfTheJiraStory()
        {
            Assert.AreEqual("Oh, someone's here to help!", NeedTexts.WorkerHelp);
        }
    }
}