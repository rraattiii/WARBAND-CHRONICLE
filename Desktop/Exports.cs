using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using static WarbandChronicle.Ink;
using static WarbandChronicle.Dialogs;

namespace WarbandChronicle;

sealed partial class JournalWindow
{
    async void Export()
    {
        try {
            if(journal?.Entries.Length>0) await ExportDialog(journal.Entries[..(index+1)]).ShowDialog(this);
        } catch(Exception e){await Error(e);}
    }

    Window ExportDialog(Entry[] entries)
    {
        var d=new Window();
        var p=new StackPanel { Spacing=7 };
        var stop=new CancellationTokenSource();
        var info=Text("",18,Wine);
        Setup(d,"Export campaign",p,570);
        var first=entries[0].Info;
        var last=entries[^1].Info;
        p.Children.Add(Text($"Through {Entry.Date(last)} at {last.CampaignTime}. Files stay on this computer.",18));
        var range=Text("Begin at "+Entry.Choice(first)+"  ▾",18,Blue,true);
        p.Children.Add(Link(range,"First save",async ()=>{
            var choice=await SelectParent(d,entries.Select(e=>e.Info).ToList());
            if(choice!=null){first=choice;range.Text="Begin at "+Entry.Choice(first)+"  ▾";}
        }));
        p.Children.Add(Caps("Campaign book"));
        var full=Tick(p,"Include the chronological journal",true);
        var notes=Tick(p,"Include personal notes in journal entries",false);
        var details=Tick(p,"Include individual transfers and political changes",false);
        var stats=Tick(p,"Include personal records",true);
        var map=Tick(p,"Show the closing settlement map in HTML",false);
        p.Children.Add(Text("Books include names and financial details. Open the HTML book offline to print it or save a PDF.",17));
        var alias=new TextBox{MaxLength=100,PlaceholderText="Optional display name · blank for anonymous",Classes={"parchment"}};
        var picture=new StackPanel();
        var money=Tick(picture,"Show gold",false);
        var land=Tick(picture,"Show personal fief count",false);
        p.Children.Add(ActionButton("Save printable HTML",()=>Write("html")));
        p.Children.Add(ActionButton("Save plain text",()=>Write("txt")));
        p.Children.Add(DoubleRule());
        p.Children.Add(Caps("Shareable picture"));
        p.Children.Add(picture);
        p.Children.Add(alias);
        p.Children.Add(ActionButton("Preview picture",()=>Write("png")));
        p.Children.Add(info);
        p.Children.Add(ActionButton("Close",()=>d.Close()));
        d.Closed+=(_,_)=>stop.Cancel();
        async void Write(string ext) {
            string? part=null;
            p.IsEnabled=false;
            try {
                var values=entries.SkipWhile(e=>e.Info.Id!=first.Id).Select(e=>e.Save).ToArray();
                var options=new BookOptions(full.IsChecked==true,notes.IsChecked==true,stats.IsChecked==true,
                    details.IsChecked==true,map.IsChecked==true);
                var token=stop.Token;
                var result=await Task.Run(()=>global::Records.Read(profile,values,token),token);
                token.ThrowIfCancellationRequested();
                using var bitmap=ext=="png"?CampaignBook.Card(result,alias.Text??"",money.IsChecked==true,land.IsChecked==true):null;
                if(bitmap!=null) {
                    var preview=new Window();
                    var view=new StackPanel {Spacing=14};
                    view.Children.Add(new Image{Source=bitmap,Height=292,Stretch=Stretch.Uniform});
                    view.Children.Add(ActionButton("Save PNG",()=>preview.Close(true)));
                    view.Children.Add(ActionButton("Cancel",()=>preview.Close(false)));
                    Setup(preview,"Picture preview",view,540);
                    if(!await preview.ShowDialog<bool>(d))return;
                }
                var file=await d.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions{
                    Title="Save to a new file",DefaultExtension=ext,SuggestedFileName="Chronicle-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"."+ext,
                    FileTypeChoices=[new FilePickerFileType(ext.ToUpperInvariant()){Patterns=["*."+ext]}]});
                if(file?.TryGetLocalPath() is not string path)return;
                if(!Path.GetExtension(path).Equals("."+ext,StringComparison.OrdinalIgnoreCase) || File.Exists(path) || !LocalFiles.Local(path)) {
                    info.Text="Choose a new local filename ending in ."+ext;return;
                }
                part=path+"."+Guid.NewGuid().ToString("N")+".tmp";
                using(var stream=new FileStream(part,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                    if(bitmap!=null)bitmap.Save(stream,new PngBitmapEncoderOptions());
                    else {
                        var content=await Task.Run(()=>{
                            Sheet? sketch=null;
                            if(options.Map && ext=="html"){
                                using var db=new HistoryStore(profile);
                                sketch=Sheet.Read(db,[values[^1]])[0];
                            }
                            return CampaignBook.Compose(result,options,ext=="html",sketch,token);
                        },token);
                        await stream.WriteAsync(System.Text.Encoding.UTF8.GetBytes(content),token);
                    }
                }
                token.ThrowIfCancellationRequested();
                File.Move(part,path);
                part=null;
                await Message(d,"Export complete","Saved "+Path.GetFileName(path)+".");
            }catch(OperationCanceledException){}
            catch(Exception e){ local.Log("Export",e);info.Text="Unable to export. Try a shorter date range or another folder."; }
            finally {
                if(part!=null)try{File.Delete(part);}catch(Exception e){local.Log("Export cleanup",e);}
                p.IsEnabled=true;
            }
        }
        return d;
    }
}
