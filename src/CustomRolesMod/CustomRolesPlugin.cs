using System;
using System.Threading.Tasks;
using Impostor.Api.Events.Managers;
using Impostor.Api.Plugins;
using CustomRolesMod.Handlers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CustomRolesMod
{
    [ImpostorPlugin(
        package: "com.example.customroles",
        name: "CustomRolesMod",
        author: "Jules",
        version: "1.0.0")]
    public class CustomRolesPlugin : PluginBase
    {
        private readonly ILogger<CustomRolesPlugin> _logger;
        private readonly IEventManager _eventManager;
        private IDisposable _unregister;

        public CustomRolesPlugin(ILogger<CustomRolesPlugin> logger, IEventManager eventManager)
        {
            _logger = logger;
            _eventManager = eventManager;
        }

        public override ValueTask EnableAsync()
        {
            _logger.LogInformation("CustomRolesMod is being enabled.");
            _unregister = _eventManager.RegisterListener(new GameEventListener(_logger));
            return default;
        }

        public override ValueTask DisableAsync()
        {
            _logger.LogInformation("CustomRolesMod is being disabled.");
            _unregister?.Dispose();
            return default;
        }
    }
}
