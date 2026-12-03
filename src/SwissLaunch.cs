using Dolphin.IO;
namespace AnimalTown.Updater;

internal static class SwissLaunch
{
    internal static string[] Arguments(string executable,string image)=>new[]{
        executable,"Autoload="+DiscLauncher.GetSwissImagePath(image),
        "AutoBoot=Yes","BS2Boot=No","Prefer Clean Boot=No"
    };
    internal static string[] ReturnArguments(string executable,string image)
    {
        if(image.Length>0){try{return Arguments(executable,image);}catch(System.ArgumentException){}}
        return new[]{executable,"Autoload=","AutoBoot=No","BS2Boot=No","Prefer Clean Boot=No"};
    }
}
