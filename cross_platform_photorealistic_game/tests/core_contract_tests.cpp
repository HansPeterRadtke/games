#include "game_core.hpp"
#include "coordinate_conventions.hpp"
#include <cmath>
#include <iostream>
#include <limits>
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

  World bad_input;
  Entity test_player; test_player.id=99; bad_input.add_entity(test_player);
  bad_input.enqueue(InputCommand(InputCommand::Type::Move,1.0,0,1.0,1));
  bad_input.step();
  require(std::abs(bad_input.player().velocity.x - 3.0/std::sqrt(2.0))<1e-12,
          "diagonal input normalized to speed cap");
  const auto before_bad=bad_input.player().velocity;
  bad_input.enqueue(InputCommand(InputCommand::Type::Move,std::numeric_limits<double>::quiet_NaN(),0,1.0,2));
  bad_input.step();
  require(bad_input.player().velocity.x==before_bad.x && bad_input.player().velocity.z==before_bad.z,
          "NaN movement input rejected without poisoning velocity");
  bad_input.enqueue(InputCommand(InputCommand::Type::Move,std::numeric_limits<double>::infinity(),0,0.0,3));
  bad_input.step();
  require(std::isfinite(bad_input.player().transform.position.x) && std::isfinite(bad_input.player().transform.position.z),
          "infinite movement input rejected without poisoning position");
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
  auto snap=w.save_snapshot(); require(snap.rfind("GCGS2 ",0)==0,"snapshot carries format version"); auto before=w.player().transform.position; World w2; require(w2.load_snapshot(snap),"snapshot reload succeeds"); require(std::abs(w2.player().transform.position.x-before.x)<1e-12,"reloaded x matches"); require(std::abs(w2.player().transform.position.y-before.y)<1e-12,"reloaded y matches");
  World iw; Entity ip; ip.id=7; ip.transform.position=Vec3(1,0,0); iw.add_entity(ip);
  iw.add_interactable(Interactable{42,Vec3(1,0.9,0),1.5,false});
  require(iw.interact(42),"nearby object interaction succeeds");
  require(iw.interactables()[0].activated,"interaction changes authoritative state");
  require(!iw.interact(42),"one-shot interaction cannot repeat");
  World malformed_interaction;
  Entity mi; mi.id=3; mi.transform.position=Vec3(1,0,0); malformed_interaction.add_entity(mi);
  malformed_interaction.add_interactable(Interactable{42,Vec3(1,0.9,0),1.5,false});
  malformed_interaction.enqueue(InputCommand(InputCommand::Type::Interact,std::numeric_limits<double>::quiet_NaN(),0,0,1));
  malformed_interaction.enqueue(InputCommand(InputCommand::Type::Interact,-1.0,0,0,2));
  malformed_interaction.enqueue(InputCommand(InputCommand::Type::Interact,4294967296.0,0,0,3));
  malformed_interaction.enqueue(InputCommand(InputCommand::Type::Interact,42.5,0,0,4));
  malformed_interaction.step();
  require(!malformed_interaction.interactables()[0].activated,"invalid interaction IDs rejected");
  malformed_interaction.enqueue(InputCommand(InputCommand::Type::Interact,42.0,0,0,5));
  malformed_interaction.step();
  require(malformed_interaction.interactables()[0].activated,"valid interaction ID accepted");
  auto isnap=iw.save_snapshot(); World ir; require(ir.load_snapshot(isnap),"interaction snapshot reload succeeds");
  require(ir.interactables().size()==1 && ir.interactables()[0].activated,"interaction state persists after reload");
  World far; Entity fp; fp.id=8; fp.transform.position=Vec3(-5,0,0); far.add_entity(fp);
  far.add_interactable(Interactable{43,Vec3(2,0.9,0),1.5,false});
  require(!far.interact(43),"out-of-range interaction is rejected");
  World dimensions; Entity custom; custom.id=91; custom.radius=0.62; custom.height=2.15;
  dimensions.add_entity(custom);
  const auto dimension_snapshot=dimensions.save_snapshot();
  World restored_dimensions;
  require(restored_dimensions.load_snapshot(dimension_snapshot),"custom dimensions snapshot reload");
  World legacy_dimensions;
  require(legacy_dimensions.load_snapshot("GCGS1 0 0.0166666667 1\n91 0 0 0 0 0 0 0 1\n0\n0\n"),
          "legacy version-one snapshot remains readable");
  require(std::abs(legacy_dimensions.player().radius-0.35)<1e-12 &&
          std::abs(legacy_dimensions.player().height-1.8)<1e-12,
          "legacy snapshot receives documented default dimensions");
  require(std::abs(restored_dimensions.player().radius-0.62)<1e-12 &&
          std::abs(restored_dimensions.player().height-2.15)<1e-12,
          "custom collision dimensions persist");
  require(!restored_dimensions.load_snapshot("GCGS2 0 0.0166666667 1\n91 0 0 0 0 0 -1 1 0 0 0 1\n0\n0\n"),
          "negative entity dimensions rejected");
  const auto preserved=ir.save_snapshot();
  const auto preserved_tick=ir.tick();
  require(!ir.load_snapshot("broken"),"invalid snapshot rejected");
  require(!ir.load_snapshot("GCGS2 -1 0.0166666667 1\n1 0 0 0 0 0.35 1.8 0 0 0 1\n0\n0\n"),
          "negative snapshot tick rejected");
  require(!ir.load_snapshot("GCGS2 18446744073709551616 0.0166666667 1\n1 0 0 0 0 0.35 1.8 0 0 0 1\n0\n0\n"),
          "overflow snapshot tick rejected");
  require(!ir.load_snapshot(std::string("BAD  ")+snap.substr(6)),"wrong snapshot magic rejected");
  require(!ir.load_snapshot(preserved.substr(0,preserved.size()-2)),"truncated snapshot rejected");
  require(!ir.load_snapshot("0 0.0166666667 999999999\n"),"oversized entity count rejected");  require(!ir.load_snapshot("0 0.0166666667 2\n1 0 0 0 0 0 0 0 1\n1 0 0 0 0 0 0 0 1\n0\n0\n"),"duplicate entity IDs rejected");
  require(!ir.load_snapshot("0 0.0166666667 1\n1 0 0 0 0 0 0 0 1\n0\n2\n42 0 0 0 1 0\n42 2 0 0 1 0\n"),"duplicate interactable IDs rejected");

  require(!ir.load_snapshot(preserved+"trailing"),"trailing snapshot content rejected");
  require(ir.tick()==preserved_tick && ir.save_snapshot()==preserved,"failed loads leave state unchanged");
  std::cout << "PASS movement, collision, jump, interaction range/state, save/reload, corrupt-save rollback\n";
}
