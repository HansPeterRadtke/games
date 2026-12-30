#include "game_core.hpp"
#include "coordinate_conventions.hpp"
#include <cmath>
#include <iostream>
using namespace gamecore;
static void tick(World&w,int n){for(int i=0;i<n;++i)w.step();}
static void require(bool ok,const char* msg){if(!ok){std::cerr<<"FAIL "<<msg<<"\n"; std::exit(1);}}
int main(){
  using namespace gamecore::coords;
  const gamecore::coords::NeutralVec3 n{1.0,2.0,3.0};
  const auto u=neutral_to_unity(n);
  if(u.x!=1.0 || u.y!=2.0 || u.z!=3.0){ std::cerr<<"FAIL Unity coordinate mapping\n"; return 10; }
  const auto ue=neutral_to_unreal(n);
  if(ue.x!=1.0 || ue.y!=3.0 || ue.z!=2.0){ std::cerr<<"FAIL Unreal coordinate mapping\n"; return 11; }
  const auto round=unreal_to_neutral(ue);
  if(round.x!=n.x || round.y!=n.y || round.z!=n.z){ std::cerr<<"FAIL Unreal inverse mapping\n"; return 12; }
  const auto mv=unreal_move_to_neutral({1.0,0.5,0.0});
  if(mv.x!=1.0 || mv.y!=0.0 || mv.z!=0.5){ std::cerr<<"FAIL Unreal movement mapping\n"; return 13; }

  World w; Entity p; p.id=1; p.transform.position=Vec3(-2,0,0); w.add_entity(p);
  w.add_static_box(Aabb(Vec3(0,0,-1),Vec3(0.5,0.8,1)));
  bool blocked=false;
  w.enqueue(InputCommand(InputCommand::Type::Move,1,0,0,1));
  for(int i=0;i<40;++i){ w.step(); for(const auto&e:w.events()) if(e.type==Event::Type::Blocked) blocked=true; }
  require(w.player().transform.position.x < 0.0,"movement reached obstacle side");
  require(blocked,"solid fence blocks direct movement");
  w.enqueue(InputCommand(InputCommand::Type::Jump,0,0,0,2)); tick(w,8);
  for(int i=0;i<60;++i){ w.enqueue(InputCommand(InputCommand::Type::Move,1,0,0,static_cast<std::uint64_t>(3+i))); w.step(); }
  require(w.player().transform.position.x > 0.85,"jumped fence and continued movement");
  auto snap=w.save_snapshot(); require(snap.rfind("GCGS1 ",0)==0,"snapshot carries format version"); auto before=w.player().transform.position; World w2; require(w2.load_snapshot(snap),"snapshot reload succeeds"); require(std::abs(w2.player().transform.position.x-before.x)<1e-12,"reloaded x matches"); require(std::abs(w2.player().transform.position.y-before.y)<1e-12,"reloaded y matches");
  World iw; Entity ip; ip.id=7; ip.transform.position=Vec3(1,0,0); iw.add_entity(ip);
  iw.add_interactable(Interactable{42,Vec3(1,0.9,0),1.5,false});
  require(iw.interact(42),"nearby object interaction succeeds");
  require(iw.interactables()[0].activated,"interaction changes authoritative state");
  require(!iw.interact(42),"one-shot interaction cannot repeat");
  auto isnap=iw.save_snapshot(); World ir; require(ir.load_snapshot(isnap),"interaction snapshot reload succeeds");
  require(ir.interactables().size()==1 && ir.interactables()[0].activated,"interaction state persists after reload");
  World far; Entity fp; fp.id=8; fp.transform.position=Vec3(-5,0,0); far.add_entity(fp);
  far.add_interactable(Interactable{43,Vec3(2,0.9,0),1.5,false});
  require(!far.interact(43),"out-of-range interaction is rejected");
  const auto preserved=ir.save_snapshot();
  const auto preserved_tick=ir.tick();
  require(!ir.load_snapshot("broken"),"invalid snapshot rejected");
  require(!ir.load_snapshot(std::string("BAD  ")+snap.substr(6)),"wrong snapshot magic rejected");
  require(!ir.load_snapshot(preserved.substr(0,preserved.size()-2)),"truncated snapshot rejected");
  require(!ir.load_snapshot("0 0.0166666667 999999999\n"),"oversized entity count rejected");
  require(!ir.load_snapshot(preserved+"trailing"),"trailing snapshot content rejected");
  require(ir.tick()==preserved_tick && ir.save_snapshot()==preserved,"failed loads leave state unchanged");
  std::cout << "PASS movement, collision, jump, interaction range/state, save/reload, corrupt-save rollback\n";
}
