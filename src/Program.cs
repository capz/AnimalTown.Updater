using System;
using System.Threading;
using System.Threading.Tasks;
using Dolphin.Diagnostics;
using Dolphin.Input;
using Dolphin.IO;
namespace AnimalTown.Updater;
internal static class Program
{
    private static int Main()
    {
        DebugOverlay.PerformanceVisible=false;DebugOverlay.TextVisible=false;
        Dolphin.Threading.Tasks.Scheduler.ProductiveWaits=true;
        using var console=new UpdaterConsole();
        using var cancel=new CancellationTokenSource();
        var destinationChoice=new TaskCompletionSource<int>();
        var downloadDestination=new TaskCompletionSource<int>();
        var cleanupChoice=new TaskCompletionSource<bool>();
        int selectedDestination=0,highlightedDestination=0;
        bool cleanupEnabled=false,choosingDestination=false;
        // Present the console before storage/network initialization can fail.
        console.Draw(Updater.Status,true,false,0,0,0,"");
        var task=UpdateWorker.Run(cancel.Token,destinationChoice.Task,downloadDestination.Task,cleanupChoice.Task);
        while(!task.IsCompleted){
            Controller.Update();
            var input=Controller.GetState(0);
            var destinations=Updater.Destinations;
            bool startupPicker=destinations.Length>1&&!destinationChoice.Task.IsCompleted;
            bool canChoose=destinations.Length>0&&!downloadDestination.Task.IsCompleted;
            if(!choosingDestination&&canChoose&&(startupPicker||input.Start.WasPressed)){
                choosingDestination=true;highlightedDestination=selectedDestination;
            }
            if(choosingDestination){
                if(cancel.IsCancellationRequested||input.B.WasPressed){
                    choosingDestination=false;
                    if(startupPicker){cancel.Cancel();destinationChoice.SetCanceled();}
                }else if(input.A.WasPressed){
                    selectedDestination=highlightedDestination;choosingDestination=false;
                    if(startupPicker)destinationChoice.SetResult(selectedDestination);
                }else if(input.DPadUp.WasPressed)highlightedDestination=(highlightedDestination+destinations.Length-1)%destinations.Length;
                else if(input.DPadDown.WasPressed)highlightedDestination=(highlightedDestination+1)%destinations.Length;
                console.DrawDestinations(destinations,highlightedDestination,canBack:!startupPicker);
                continue;
            }
            int phase=Updater.Phase;
            var destination=canChoose?destinations[selectedDestination]:null;
            bool cleanupAvailable=destination!=null?destination.CanBoot:Updater.CleanupAvailable;
            if(!cleanupChoice.Task.IsCompleted){
                if(input.B.WasPressed)cancel.Cancel();
                // The worker waits here for the last choice shown by the UI.
                if(phase==Updater.InstallationPhase)cleanupChoice.SetResult(cleanupEnabled);
                else if(cleanupAvailable&&input.Z.WasPressed)cleanupEnabled=!cleanupEnabled;
            }
            if(Updater.AwaitingDownloadDestination&&!downloadDestination.Task.IsCompleted){
                if(cancel.IsCancellationRequested)downloadDestination.SetCanceled();
                else downloadDestination.SetResult(selectedDestination);
            }
            console.Draw(Updater.Status,true,false,phase,Updater.DownloadedBytes,Updater.TotalBytes,Updater.Artifact,
                summary:Updater.ReleaseSummary,updateVersion:Updater.ReleaseVersion,cleanupEnabled:cleanupEnabled,
                destination:destination?.Label??Updater.DestinationLabel,cleanupAvailable:cleanupAvailable,
                destinationAvailable:canChoose&&!downloadDestination.Task.IsCompleted);
        }
        try{
            using var launch=task.GetAwaiter().GetResult();
            if(launch==null){
                while(true){
                    Controller.Update();if(Controller.GetState(0).B.WasPressed)return ReturnToGame(console);
                    console.Draw(Updater.Status,false,false,Updater.Phase,0,0,"",destination:Updater.DestinationLabel);
                }
            }
            if(Updater.CleanupWarning.Length>0){
                while(true){
                    Controller.Update();
                    if(Controller.GetState(0).A.WasPressed)break;
                    console.Draw("AnimalTown is ready to start",false,true,Updater.InstallationPhase,
                        Updater.DownloadedBytes,Updater.TotalBytes,Updater.Artifact,Updater.CleanupWarning,cleanupWarning:true);
                }
            }
            DolLauncher.RequestLaunch(launch);
            return 0;
        }catch(OperationCanceledException){return ReturnToGame(console);}
        catch(Exception error){
            string message=error.Message??"";
            if(message.Length==0)message="The console could not complete this operation.";
            string kind=error is OutOfMemoryException?"OutOfMemoryException":error is System.IO.FileNotFoundException?"FileNotFoundException":
                error is System.IO.DirectoryNotFoundException?"DirectoryNotFoundException":error is UnauthorizedAccessException?"UnauthorizedAccessException":
                error is System.IO.IOException?"IOException":error is FormatException?"FormatException":error is ArgumentException?"ArgumentException":
                error is OperationCanceledException?"OperationCanceledException":error is TimeoutException?"TimeoutException":
                error is InvalidOperationException?"InvalidOperationException":"Exception";
            string detail=kind+(string.IsNullOrEmpty(error.Message)?" (no native message)":"");
            if(Updater.CurrentPath.Length>0)detail+="\n"+Updater.CurrentPath;
            while(true){Controller.Update();if(Controller.GetState(0).B.WasPressed)return ReturnToGame(console);console.Draw(message,false,true,Updater.Phase,Updater.DownloadedBytes,Updater.TotalBytes,Updater.Artifact,detail,Updater.Operation);}
        }
    }

    private static int ReturnToGame(UpdaterConsole console)
    {
        while(true){
            var task=UpdateWorker.Run(Updater.PrepareReturnAsync);
            while(!task.IsCompleted){
                Controller.Update();
                console.Draw("Preparing to return through Swiss",true,false,6,0,0,"");
            }
            try{
                using var launch=task.GetAwaiter().GetResult()??throw new System.IO.IOException("No return launcher available");
                // Swiss uses a held B to override autoload. Consume the exit press here.
                Controller.Update();
                while(Controller.GetState(0).B.IsHeld){
                    console.Draw("Release B to return through Swiss",false,false,6,0,0,"",showReturn:false);
                    Controller.Update();
                }
                DolLauncher.RequestLaunch(launch);
                return 0;
            }catch(Exception error){
                while(true){
                    Controller.Update();if(Controller.GetState(0).A.WasPressed)break;
                    console.Draw("Could not return through Swiss",false,true,6,0,0,"",error.Message, retryReturn:true);
                }
            }
        }
    }
}
