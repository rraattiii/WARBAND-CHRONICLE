using Avalonia.Controls;
using static WarbandChronicle.Ink;
using static WarbandChronicle.Dialogs;
using static WarbandChronicle.JournalText;

namespace WarbandChronicle;

sealed partial class JournalWindow
{
    async void Records()
    {
        try {
            var entries=journal!.Entries[..(index+1)];
            var ledger=await Task.Run(()=>global::Records.Read(profile,entries.Select(e=>e.Save).ToArray()));
            if(!closed) await RecordDialog(ledger).ShowDialog(this);
        } catch(Exception e){await Error(e);}
    }

    Window RecordDialog(Records ledger,int start=0)
    {
        var d=new Window { Width=740 };
        var p=new StackPanel {Spacing=8};
        Setup(d,"Campaign records",p,560);
        d.Width=740;
        void Draw(int mode) {
            p.Children.Clear();
            p.Children.Add(Sections(["Records","Milestones","Changes"],mode,Draw));
            var rows=ledger.Path;
            var span=(rows[^1].Info.GameTicks-rows[0].Info.GameTicks)/100000.0;
            p.Children.Add(Text($"{Count(rows.Length,"save")} · {Entry.Date(rows[0].Info)} to {Entry.Date(rows[^1].Info)} · {span:N1} campaign hours",17));
            void Item(int pos,string label,string value) {
                var save=rows[pos].Info;
                var line=Grid("42*,27*,31*");
                line.Place(Text(label,18,Blue,true));
                line.Place(Text(value,18),1);
                line.Place(Text($"{Entry.Date(save)} · {save.CampaignTime}",16),2);
                p.Children.Add(Rule());
                var item=Link(line,label,()=>{d.Close(); Select(pos);});
                item.HorizontalAlignment=item.HorizontalContentAlignment=Avalonia.Layout.HorizontalAlignment.Stretch;
                foreach (var cell in line.Children.OfType<TextBlock>()) cell.Margin = new(0,6,10,6);
                p.Children.Add(item);
            }
            if (mode==2) {
                var options=new[]{"All events","Personal","Army","Wealth","Quests","Politics","Holdings"};
                var list=new StackPanel();
                var filter=Text("All events ▾",18,Blue,true);
                void Show(string group) {
                    p.Children.Remove(list);
                    list.Children.Clear();
                    int before=p.Children.Count;
                    for(int i=rows.Length-1;i>0;i--){
                        var e=new Entry(rows[i],rows[i-1]);
                        if(group switch {
                            "Personal"=>e.Progression.Count==0 && e.Info.Level==rows[i-1].Info.Level,
                            "Army"=>e.Troops.Length==0 && e.Info.Morale==rows[i-1].Info.Morale,
                            "Wealth"=>e.Info.Gold==rows[i-1].Info.Gold,
                            "Quests"=>e.Quests.Length==0,
                            "Politics"=>e.Save.Politics is not {Length:>0},
                            "Holdings"=>e.Save.Transfers is not {Length:>0},_=>false
                        })continue;
                        Item(i,e.Heading,$"Save {i+1}");
                    }
                    if(before==p.Children.Count)p.Children.Add(Text("No changes recorded in this group."));
                    foreach(var control in p.Children.Skip(before).ToArray()){p.Children.Remove(control);list.Children.Add(control);}
                    p.Children.Add(list);
                }
                p.Children.Add(Link(filter,"Filter changes",async ()=>{
                    var choice=await Dialogs.Choose("Filter changes",options,x=>x).ShowDialog<string?>(d);
                    if(choice!=null){filter.Text=choice+" ▾";Show(choice);}
                }));
                Show(options[0]);
            } else {
                p.Children.Add(Text(mode==0 ? "Select a figure to return to that save." :
                    "First seen in this journal. An event may have happened before we began keeping records.",17,Wine));
                foreach(var item in mode==0?ledger.Best:ledger.Firsts) Item(item.Position,item.Label,item.Value);
            }
            p.Children.Add(ActionButton("Close",()=>d.Close()));
        }
        Draw(start); return d;
    }

    async void Notes()
    {
        try {
            var e=journal!.Entries[index];
            var d=new Window();
            var panel=new StackPanel {Spacing=12};
            var field=new TextBox {Text=e.Save.Note,AcceptsReturn=true,MaxLength=8000,Height=185,
                TextWrapping=Avalonia.Media.TextWrapping.Wrap,Classes={"parchment"}};
            panel.Children.Add(Text(Entry.Choice(e.Info),18));
            panel.Children.Add(field);
            panel.Children.Add(Text("This note belongs to this save. Books leave it out unless you choose to include notes.",17));
            Avalonia.Automation.AutomationProperties.SetName(field,"Personal note");
            if(e.Save.Note!=null)panel.Children.Add(ActionButton("Remove note",()=>d.Close("remove")));
            Setup(d,"Personal note",panel,515,Actions(Primary("Save note",()=>d.Close("save")),ActionButton("Cancel",()=>d.Close())));
            var action=await d.ShowDialog<string?>(this);
            if(action==null)return;
            string? text=action=="remove"?null:field.Text;
            if(string.IsNullOrWhiteSpace(text)&&e.Save.Note!=null&&!await Confirm(this,"Remove this note?","Remove"))return;
            using var db=new HistoryStore(profile);
            db.Annotate(e.Info.Id,text);
            await Load(journal.Label,journal.Entries[^1].Info.Id,index);
        } catch(Exception e){await Error(e);}
    }
}
