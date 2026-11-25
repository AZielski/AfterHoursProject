using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Zaliczenie.ApiService.Auth;
using Zaliczenie.ApiService.Hubs.Interfaces;

namespace Zaliczenie.ApiService.Hubs;

[Authorize(Policy = AuthPolicies.Panel)]
public class ReportsHub : Hub<IReportsHubClient> { }
