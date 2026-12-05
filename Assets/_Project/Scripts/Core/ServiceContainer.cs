using System;
using System.Collections.Generic;
using UnityEngine;
using Panahon.V2.Data;

namespace Panahon.V2.Core
{
    /// <summary>
    /// Persistent DontDestroyOnLoad service registry shared across Boot, MainMenu, Lobby, Gameplay Eras, and MatchSummary.
    /// </summary>
    public class ServiceContainer : MonoBehaviour
    {
        public const string RegistryResourcePath = "PanahonGameRegistry";

        public static ServiceContainer Instance { get; private set; }

        private readonly Dictionary<Type, object> services = new Dictionary<Type, object>();

        public GameRegistrySO Registry { get; private set; }
        public GameStateMachine StateMachine { get; private set; }
        public SaveSettingsService Settings { get; private set; }
        public PlatformAdapter Platform { get; private set; }
        public SceneLoader SceneLoader { get; private set; }
        public SessionContext Session { get; private set; }

        public static ServiceContainer EnsureInitialized()
        {
            if (Instance != null) return Instance;

            var existing = FindAnyObjectByType<ServiceContainer>();
            if (existing != null)
            {
                Instance = existing;
                existing.InitializeIfNeeded();
                return existing;
            }

            var root = new GameObject("PANAHON_PersistentBootstrap");
            var container = root.AddComponent<ServiceContainer>();
            container.InitializeIfNeeded();
            return container;
        }

        private bool initialized;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            InitializeIfNeeded();
        }

        private void InitializeIfNeeded()
        {
            if (initialized) return;
            initialized = true;

            Registry = Resources.Load<GameRegistrySO>(RegistryResourcePath);
            Settings = new SaveSettingsService();
            Platform = new PlatformAdapter();
            Platform.ConfigureRuntime(Settings.Current);

            StateMachine = new GameStateMachine();
            Session = new SessionContext();
            Session.BindRegistry(Registry);

            SceneLoader = GetComponent<SceneLoader>() ?? gameObject.AddComponent<SceneLoader>();

            RegisterService(Settings);
            RegisterService(Platform);
            RegisterService(StateMachine);
            RegisterService(Session);
            RegisterService(SceneLoader);
        }

        public void RegisterService<T>(T service) where T : class
        {
            if (service == null) return;
            services[typeof(T)] = service;
        }

        public bool TryGetService<T>(out T service) where T : class
        {
            if (services.TryGetValue(typeof(T), out object raw) && raw is T typed)
            {
                service = typed;
                return true;
            }
            service = null;
            return false;
        }

        public T GetService<T>() where T : class
        {
            TryGetService<T>(out var service);
            return service;
        }
    }
}
