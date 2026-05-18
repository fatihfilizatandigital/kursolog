using System.Threading.Tasks;
using Microsoft.AspNet.SignalR;

namespace kursolog.Hubs
{
    public class AuctionHub : Hub
    {
        public Task JoinAuctionGroup(int auctionId)
        {
            return Groups.Add(Context.ConnectionId, GetGroupName(auctionId));
        }

        public Task LeaveAuctionGroup(int auctionId)
        {
            return Groups.Remove(Context.ConnectionId, GetGroupName(auctionId));
        }

        public static string GetGroupName(int auctionId)
        {
            return "auction-" + auctionId;
        }
    }
}
