using System;
using Dolphin.Graphics;
using Dolphin.Timing;
namespace AnimalTown.Updater;

internal sealed class UpdaterConsole : IDisposable
{
    private const float Left=48,Width=544,BodyTop=111,FooterY=391;
    private const float SummaryGap=14,SummaryLabelHeight=17;
    private readonly GraphicsDevice device=GraphicsDevice.Default;
    private readonly Font font=Font.FromSystem();
    private readonly Draw2D ui=new Draw2D(GraphicsDevice.Default,new Draw2DOptions{Width=640,Height=480,ScaleMode=CanvasScaleMode.Fit,VertexCapacity=8192,SpriteCapacity=32});
    private readonly string[] lines=new string[5],failureLines=new string[3],operationLines=new string[2],detailLines=new string[3];
    private readonly string[] summaryLines=new string[4];
    private readonly Func<string,float> measure,measureDiagnostic;
    private readonly float scale,lineHeight,dotCell,diagnosticScale,diagnosticLineHeight;
    private readonly long began=Clock.Timestamp;
    private readonly DownloadSpeed speed=new DownloadSpeed();
    private string cachedStatus="",cachedTransfer="",cachedPercent="",cachedOperation="",cachedDetail="";
    private string cachedSummary="",cachedVersion="",summaryTitle="WHAT'S NEW";
    private bool cachedFailed;
    private int lineCount=1,operationCount,detailCount,summaryCount,lastPercent=-1;private long lastReceived=-1,lastTotal=-1;
    private readonly Color32 ink=new Color32(55,60,65),muted=new Color32(100,106,113),rule=new Color32(188,193,199);
    private readonly Color32 background=new Color32(232,234,237);
    internal UpdaterConsole(){scale=20f/font.CellHeight;lineHeight=Math.Max(24,font.LineHeight*scale);dotCell=font.MeasureText(".",scale).X+3;diagnosticScale=14f/font.CellHeight;diagnosticLineHeight=Math.Max(18,font.LineHeight*diagnosticScale);measure=Measure;measureDiagnostic=MeasureDiagnostic;}
    private float Measure(string text)=>font.MeasureText(text,scale).X;
    private float MeasureDiagnostic(string text)=>font.MeasureText(text,diagnosticScale).X;
    internal void Draw(string status,bool busy,bool failed,int phase,long received,long total,string artifact,string detail="",string operation="",
        string summary="",string updateVersion="",bool cleanupEnabled=false,bool cleanupWarning=false,string destination="",
        bool cleanupAvailable=true,bool destinationAvailable=false,bool retryReturn=false,bool showReturn=true)
    {
        speed.Update(busy&&!failed&&phase==3,received,total,Clock.Timestamp);
        if(status!=cachedStatus||failed!=cachedFailed){cachedStatus=status;cachedFailed=failed;lineCount=ConsoleText.Wrap(status,Width-dotCell*3-10,measure,failed?failureLines:lines);}
        if(operation!=cachedOperation){cachedOperation=operation;operationCount=operation.Length>0?ConsoleText.Wrap(operation,Width,measureDiagnostic,operationLines):0;}
        if(detail!=cachedDetail){cachedDetail=detail;detailCount=detail.Length>0?ConsoleText.Wrap(detail,Width,measureDiagnostic,detailLines):0;}
        if(summary!=cachedSummary){
            cachedSummary=summary;
            summaryCount=summary.Length>0?ConsoleText.Wrap(summary,Width,measureDiagnostic,summaryLines):0;
        }
        if(updateVersion!=cachedVersion){
            cachedVersion=updateVersion;
            summaryTitle=updateVersion.Length>0?"WHAT'S NEW IN "+updateVersion:"WHAT'S NEW";
        }
        int percent=ConsoleText.Percent(received,total);
        if(received!=lastReceived||total!=lastTotal){lastReceived=received;lastTotal=total;cachedTransfer=ConsoleText.Transfer(received,total);}
        if(percent!=lastPercent){lastPercent=percent;cachedPercent=percent+"%";}
        BeginFrame(destination);
        float bodyHeight=failed?30+lineCount*lineHeight+(operationCount>0?34+operationCount*diagnosticLineHeight:0)+(detailCount>0?12+detailCount*diagnosticLineHeight:0):12+18+lineCount*lineHeight+28+(total>0?64:20);
        float summaryHeight=busy&&!failed&&total>0&&summaryCount>0?SummaryGap+SummaryLabelHeight+summaryCount*diagnosticLineHeight:0;
        // Leave room for the filename beneath the bar, even if the status wraps.
        if(BodyTop+bodyHeight+summaryHeight+4>FooterY)summaryHeight=0;
        float y=Math.Max(BodyTop,(480-bodyHeight-summaryHeight)/2);
        Text(failed?(cleanupWarning?"CLEANUP INCOMPLETE":"UPDATE STOPPED"):Stage(phase),Left,y,11,muted);
        if(failed)Right(Stage(phase),Left+Width,y,11,muted);
        else if(speed.Text.Length>0)Right(speed.Text,Left+Width,y,11,muted);
        y+=30;var statusLines=failed?failureLines:lines;
        for(int i=0;i<lineCount;i++)ui.DrawText(font,statusLines[i]??"",new Vector2(Left,y+i*lineHeight),ink,scale);
        if(busy&&!failed){
            float x=Left+Measure(lines[lineCount-1]??"")+10,lastY=y+(lineCount-1)*lineHeight;
            int mask=ConsoleText.Dots((int)((Clock.Timestamp-began)/300000%6));
            for(int i=0;i<3;i++)if((mask&(1<<i))!=0)ui.DrawText(font,".",new Vector2(x+i*dotCell,lastY),ink,scale);
        }
        y+=lineCount*lineHeight;
        if(failed){
            if(operationCount>0){
                y+=18;Text("LAST OPERATION",Left,y,11,muted);y+=16;
                for(int i=0;i<operationCount;i++)ui.DrawText(font,operationLines[i],new Vector2(Left,y+i*diagnosticLineHeight),ink,diagnosticScale);
                y+=operationCount*diagnosticLineHeight;
            }
            if(detailCount>0){
                y+=12;
                for(int i=0;i<detailCount;i++)ui.DrawText(font,detailLines[i],new Vector2(Left,y+i*diagnosticLineHeight),muted,diagnosticScale);
            }
        }else if(total>0){
            if(summaryHeight>0){
                y+=SummaryGap;
                Text(summaryTitle,Left,y,11,muted);
                y+=SummaryLabelHeight;
                for(int i=0;i<summaryCount;i++)ui.DrawText(font,summaryLines[i],new Vector2(Left,y+i*diagnosticLineHeight),ink,diagnosticScale);
                y+=summaryCount*diagnosticLineHeight;
            }
            y+=28;
            Text(cachedPercent,Left,y,28,ink);Right(cachedTransfer,Left+Width,y+12,14,muted);
            ui.FillRectangle(new RectF(Left,y+43,Width,3),rule);
            if(percent>0)ui.FillRectangle(new RectF(Left,y+43,Width*percent/100,3),ink);
            if(artifact.Length>0)Text(artifact,Left,y+57,11,muted);
            if(speed.Eta.Length>0)Right(speed.Eta,Left+Width,y+57,11,muted);
        }else Text("GITHUB RELEASES / NKIT IMAGE",Left,y+28,12,muted);
        ui.FillRectangle(new RectF(Left,FooterY,Width,1),rule);
        if(retryReturn)Text("A  RETRY",Left,409,12,muted);
        else if((failed||!busy)&&showReturn)Text(cleanupWarning?"A  START GAME":"B  RETURN",Left,409,12,muted);
        if(busy&&!failed&&phase<5){
            Text("B  CANCEL",Left,destinationAvailable?400:409,12,muted);
            if(destinationAvailable)Text("START  DESTINATION",Left,416,11,ink);
            if(cleanupAvailable) DrawCleanupToggle(cleanupEnabled);
        }
        ui.End();device.EndFrame();
    }
    internal void DrawDestinations(UpdateVolume[] destinations,int selected,bool canBack=false)
    {
        BeginFrame("");
        Text("Choose where to save the update",Left,BodyTop+16,20,ink);
        for(int i=0;i<destinations.Length;i++){
            var volume=destinations[i];
            float y=172+i*45;
            if(i==selected)ui.FillRectangle(new RectF(Left,y,Width,37),rule);
            Text(volume.Label,Left+12,y+9,16,ink);
            Right(volume.GamesDirectory,Left+Width-12,y+11,13,ink);
        }
        ui.FillRectangle(new RectF(Left,FooterY,Width,1),rule);
        Text("D-PAD  MOVE",Left,409,12,muted);
        Text("A  SELECT",Left+Width/2-35,409,12,muted);
        Right(canBack?"B  BACK":"B  CANCEL",Left+Width,409,12,muted);
        ui.End();device.EndFrame();
    }
    private void BeginFrame(string destination)
    {
        device.BeginFrame(background);ui.Begin();
        Text("ANIMALTOWN",Left,53,16,ink);
        Right(destination.Length>0?destination:"SYSTEM UPDATE / GCN",Width+Left,57,11,muted);
        ui.FillRectangle(new RectF(Left,87,Width,1),rule);
    }
    private void DrawCleanupToggle(bool enabled)
    {
        const float width=60,height=22,left=Left+Width-width,top=404;
        Right("Z  DELETE OLDER COPIES ON ALL WRITABLE CARDS",left-12,409,12,ink);
        ui.FillRectangle(new RectF(left,top,width,height),enabled?ink:rule);
        float thumb=enabled?left+width-18:left+4;
        ui.FillRectangle(new RectF(thumb,top+4,14,14),enabled?background:ink);
        Text(enabled?"ON":"OFF",left+(enabled?11:25),410,11,enabled?background:ink);
    }
    private void Text(string text,float x,float y,float height,Color32 color)=>ui.DrawText(font,text,new Vector2(x,y),color,height/font.CellHeight);
    private void Right(string text,float right,float y,float height,Color32 color)
    {float size=height/font.CellHeight;ui.DrawText(font,text,new Vector2(right-font.MeasureText(text,size).X,y),color,size);}
    private static string Stage(int phase)
    {
        switch(phase){case 1:return "01 / NETWORK";case 2:return "02 / RELEASE CHECK";case 3:return "03 / TRANSFER";case 4:return "04 / VERIFICATION";case 5:return "05 / INSTALLATION";case 6:return "06 / RESTART";default:return "00 / STORAGE";}
    }
    public void Dispose(){ui.Dispose();font.Dispose();}
}
