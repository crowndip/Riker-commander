using System.Threading.Tasks;
using RikerCommander.Services.Abstractions.RecursiveSearch;
using RikerCommander.Services.RecursiveSearch;
using Xunit;

namespace RikerCommander.Services.Tests.RecursiveSearch;

public class RecursiveSearchResultTests
{
    private const string NodePath = "NodePath";

    [Fact]
    public async Task TestTask()
    {
        var isTaskCalled = false;
        Task TaskFactory(INodeFoundEventPublisher r)
        {
            isTaskCalled = r is not null;

            return Task.CompletedTask;
        }

        var result = new RecursiveSearchResult(TaskFactory);

        await result.Task.Value;

        Assert.True(isTaskCalled);
    }

    [Fact]
    public void TestEvent()
    {
        static Task TaskFactory(INodeFoundEventPublisher r) => Task.CompletedTask;

        var isCallbackCalled = false;

        var result = new RecursiveSearchResult(TaskFactory);
        result.NodeFoundEvent += (sender, args) => isCallbackCalled = args.NodePath == NodePath;

        result.RaiseNodeFoundEvent(NodePath);

        Assert.True(isCallbackCalled);
    }
}