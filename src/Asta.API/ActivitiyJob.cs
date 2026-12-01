//namespace Asta.API
//{
//    public class ActivitiyJob : BackgroundService
//    {
//        protected override Task ExecuteAsync(CancellationToken stoppingToken)
//        {

//            var loopTimeInMinutes = TimeSpan.FromMinutes(10);
//            while (!stoppingToken.IsCancellationRequested)
//            {


//                Task.Delay(loopTimeInMinutes, stoppingToken).Wait();
//            }
//        }
//    }
//}
