using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using RikerCommander.Configuration;
using RikerCommander.DependencyInjection;
using RikerCommander.ViewModels.Implementations;
using Splat;
using Xunit;

namespace RikerCommander.Tests;

[Collection("DiTests")]
public class DependencyInjectionTests
{
    [Fact]
    public void TestRegistrations()
    {
        var resolver = new MutableDependencyResolver(Locator.CurrentMutable);
        Bootstrapper.Register(resolver, Locator.Current, new DataAccessConfiguration());

        resolver
            .RegisteredTypes
            .ForEach(type => Locator.Current.GetRequiredService(type));
    }

    [Fact]
    public void TestDialogRegistrations()
    {
        var resolver = new MutableDependencyResolver(Locator.CurrentMutable);
        Bootstrapper.Register(resolver, Locator.Current, new DataAccessConfiguration());

        var viewModelsAssembly = Assembly.GetAssembly(typeof(ViewModelBase));
        var dialogTypes = viewModelsAssembly
            .GetTypes()
            .Where(t => t.FullName.EndsWith("DialogViewModel"))
            .ToArray();
        Assert.NotEmpty(dialogTypes);

        var areAllDialogsRegistered = dialogTypes.All(t => resolver.RegisteredTypes.Contains(t));
        Assert.True(areAllDialogsRegistered);
    }

    private class MutableDependencyResolver : IMutableDependencyResolver
    {
        private readonly IMutableDependencyResolver _inner;

        public List<Type> RegisteredTypes { get; }

        public MutableDependencyResolver(IMutableDependencyResolver inner)
        {
            _inner = inner;

            RegisteredTypes = new List<Type>();
        }

        public bool HasRegistration(Type serviceType, string contract = null) =>
            _inner.HasRegistration(serviceType, contract);

        public bool HasRegistration(Type serviceType) =>
            _inner.HasRegistration(serviceType);

        public bool HasRegistration<T>() =>
            _inner.HasRegistration<T>();

        public bool HasRegistration<T>(string contract) =>
            _inner.HasRegistration<T>(contract);

        public void Register(Func<object> factory, Type serviceType, string contract = null)
        {
            RegisteredTypes.Add(serviceType);

            _inner.Register(factory, serviceType, contract);
        }

        public void Register(Func<object> factory, Type serviceType)
        {
            RegisteredTypes.Add(serviceType);

            _inner.Register(factory, serviceType);
        }

        public void Register<T>(Func<T> factory)
        {
            RegisteredTypes.Add(typeof(T));

            _inner.Register(factory);
        }

        public void Register<T>(Func<T> factory, string contract)
        {
            RegisteredTypes.Add(typeof(T));

            _inner.Register(factory, contract);
        }

        public void Register<TService, TImplementation>()
            where TService : class
            where TImplementation : class, TService, new()
        {
            RegisteredTypes.Add(typeof(TService));

            _inner.Register<TService, TImplementation>();
        }

        public void Register<TService, TImplementation>(string contract)
            where TService : class
            where TImplementation : class, TService, new()
        {
            RegisteredTypes.Add(typeof(TService));

            _inner.Register<TService, TImplementation>(contract);
        }

        public void UnregisterCurrent(Type serviceType, string contract = null) =>
            _inner.UnregisterCurrent(serviceType, contract);

        public void UnregisterCurrent(Type serviceType) =>
            _inner.UnregisterCurrent(serviceType);

        public void UnregisterCurrent<T>() =>
            _inner.UnregisterCurrent<T>();

        public void UnregisterCurrent<T>(string contract) =>
            _inner.UnregisterCurrent<T>(contract);

        public void UnregisterAll(Type serviceType, string contract = null) =>
            _inner.UnregisterAll(serviceType, contract);

        public void UnregisterAll(Type serviceType) =>
            _inner.UnregisterAll(serviceType);

        public void UnregisterAll<T>() =>
            _inner.UnregisterAll<T>();

        public void UnregisterAll<T>(string contract) =>
            _inner.UnregisterAll<T>(contract);

        public IDisposable ServiceRegistrationCallback(Type serviceType, string contract, Action<IDisposable> callback) =>
            _inner.ServiceRegistrationCallback(serviceType, contract, callback);

        public IDisposable ServiceRegistrationCallback(Type serviceType, Action<IDisposable> callback) =>
            _inner.ServiceRegistrationCallback(serviceType, callback);

        public IDisposable ServiceRegistrationCallback<T>(Action<IDisposable> callback) =>
            _inner.ServiceRegistrationCallback<T>(callback);

        public IDisposable ServiceRegistrationCallback<T>(string contract, Action<IDisposable> callback) =>
            _inner.ServiceRegistrationCallback<T>(contract, callback);

        public void RegisterConstant<T>(T value)
            where T : class
        {
            RegisteredTypes.Add(typeof(T));

            _inner.RegisterConstant(value);
        }

        public void RegisterConstant<T>(T value, string contract)
            where T : class
        {
            RegisteredTypes.Add(typeof(T));

            _inner.RegisterConstant(value, contract);
        }

        public void RegisterLazySingleton<T>(Func<T> factory)
            where T : class
        {
            RegisteredTypes.Add(typeof(T));

            _inner.RegisterLazySingleton(factory);
        }

        public void RegisterLazySingleton<T>(Func<T> factory, string contract)
            where T : class
        {
            RegisteredTypes.Add(typeof(T));

            _inner.RegisterLazySingleton(factory, contract);
        }
    }
}