using Microsoft.Owin;
using Owin;

[assembly: OwinStartup(typeof(kursolog.Startup))]

namespace kursolog
{
    public class Startup
    {
        public void Configuration(IAppBuilder app)
        {
            app.MapSignalR();
        }
    }
}
