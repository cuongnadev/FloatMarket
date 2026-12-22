#if UNITY_5_3_OR_NEWER
using GheGame.Core.Events;
using GheGame.Core.Unity;
using NUnit.Framework;

namespace GheGame.Tests.EditMode
{
  [TestFixture]
  public class RuntimeInfraTests
  {
    private readonly struct SampleEvent
    {
      public readonly int Value;
      public SampleEvent(int value) => Value = value;
    }

    [Test]
    public void EventBus_SubscribePublishUnsubscribe_WorksCleanly()
    {
      var bus = new EventBus();
      int received = 0;
      void Handler(SampleEvent evt) => received += evt.Value;

      bus.Subscribe<SampleEvent>(Handler);
      bus.Publish(new SampleEvent(5));
      Assert.AreEqual(5, received);

      bus.Unsubscribe<SampleEvent>(Handler);
      bus.Publish(new SampleEvent(10));
      Assert.AreEqual(5, received);
    }

    [Test]
    public void ShaderRegistry_CachesAndResets()
    {
      ShaderRegistry.ResetStaticState();
      Assert.AreEqual(0, ShaderRegistry.CachedCount);

      var shader = ShaderRegistry.Find("Sprites/Default");
      Assert.IsNotNull(shader);
      Assert.AreEqual(1, ShaderRegistry.CachedCount);

      var cachedAgain = ShaderRegistry.FindWithFallback("NonExistent/Shader", "Sprites/Default");
      Assert.AreSame(shader, cachedAgain);

      ShaderRegistry.ResetStaticState();
      Assert.AreEqual(0, ShaderRegistry.CachedCount);
    }
  }
}
#endif
