using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace Tuanli {
    internal partial class CatArt {
        // Authored in the 768 x 768 standing sprite's coordinates. Cache each
        // piece in its own transparent rectangle, keeping the original origin.
        sealed class SeaPart : IDisposable {
            readonly Bitmap bitmap;
            readonly RectangleF box;
            internal SeaPart(Bitmap art,GraphicsPath path,float scale=1){
                var r=path.GetBounds();
                int x=(int)Math.Floor(r.X*scale)-2,y=(int)Math.Floor(r.Y*scale)-2;
                int w=(int)Math.Ceiling(r.Right*scale)-x+2,h=(int)Math.Ceiling(r.Bottom*scale)-y+2;
                box=new RectangleF(x/scale,y/scale,w/scale,h/scale);
                bitmap=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
                using(var canvas=Graphics.FromImage(bitmap))
                {
                    canvas.SmoothingMode=SmoothingMode.AntiAlias;
                    canvas.TranslateTransform(-x,-y);
                    canvas.ScaleTransform(scale,scale);
                    canvas.SetClip(path);
                    canvas.ResetTransform();canvas.DrawImageUnscaled(art,-x,-y);
                }
            }
            public void Dispose(){bitmap.Dispose();}
            internal void Draw(Graphics canvas){
                canvas.DrawImage(bitmap,box,new RectangleF(0,0,bitmap.Width,bitmap.Height),GraphicsUnit.Pixel);
            }
        }

        readonly Dictionary<string,SeaPart> seaParts=new Dictionary<string,SeaPart>();
        void SeaCut(string path){
            SeaPart part;
            if(!seaParts.TryGetValue(path,out part)){
                part=new SeaPart(SeaArt.Standing,PathOf(path));
                seaParts.Add(path,part);
            }
            part.Draw(g);
        }
        GraphicsState SeaHinge(float x,float y,float a,float dx=0,float dy=0){
            var s=At(x+dx,y+dy,a);g.TranslateTransform(-x,-y);return s;
        }

        // The caudal peduncle sits behind the dress. Complete the section
        // originally hidden by the right leg, then articulate the fork at its tip.
        void SeaFluke(float root,float tip){
            var s=SeaHinge(407,598,root);
            // Redraw the entire concealed root to avoid carrying over pixels
            // from the skirt, white stockings or the other leg as it swings.
            const string stem="M 352 603 C 383 666 433 703 502 702 C 565 702 619 651 612 572 L 587 572 C 581 638 530 641 465 607 L 419 564 Z";
            Shade(stem,"253065","455BA4",565,707);
            Shape("M 356 609 C 387 667 435 702 502 702 C 563 702 607 651 611 603 C 595 672 486 722 398 633 Z","B5B8DA");
            Shape(stem,null,"191530",2);
            Shape("M 393 601 C 447 593 474 621 529 630 C 493 630 475 673 517 679 C 480 683 433 666 393 634 Z","63263064");
            var shine=At(542,645,-28);
            E(0,0,6,2.6f,"776E8ADC");E(11,0,2.4f,1.7f,"998B9EE1");
            E(-18,6,2.5f,1.5f,"555B76D3");End(shine);
            var f=SeaHinge(600,577,tip);
            E(599,575,11,12,"354889");
            SeaCut("M 532 531 L 579 536 L 604 514 L 638 501 L 672 482 L 693 464 L 710 578 L 609 580 L 584 579 L 547 581 Z");
            End(f);End(s);
        }
        // Sock and shoe are a rigid lower limb. The thigh and knee continue
        // under the hem even at the highest step of a walk or a jump.
        void SeaLeg(bool right,float sweep,float rise,float toe){
            float x=right?430:314;
            var hip=SeaHinge(x,587,sweep,0,-rise);
            if(right){
                Shape("M 373 591 L 445 574 L 464 672 C 450 680 430 688 419 684 Z","EDB7AD","361F30",2);
                var ankle=SeaHinge(443,677,toe);
                SeaCut("M 411 663 L 459 653 L 466 669 C 471 667 482 683 471 688 L 476 714 L 501 755 L 408 756 L 419 696 L 414 686 L 419 674 Z");
                End(ankle);
            }else{
                Shape("M 293 580 L 358 588 L 327 670 C 318 677 296 676 286 669 Z","EFB8AD","361F30",2);
                var ankle=SeaHinge(304,674,toe);
                SeaCut("M 287 648 L 323 651 L 335 651 L 331 667 L 351 681 L 352 741 L 249 741 L 248 672 L 284 662 Z");
                End(ankle);
            }
            End(hip);
        }
        void SeaHair(float tilt){
            var s=SeaHinge(390,284,tilt);
            // Rear locks continue behind the cheeks and shoulders.
            Shape("M 271 287 C 239 347 239 412 273 453 C 296 474 356 473 390 446 C 440 461 470 472 514 459 C 578 432 572 341 539 266 Z","293570","1B1735",2);
            Shape("M 273 306 C 219 355 256 459 278 470 L 292 455 C 263 423 254 384 291 325 Z","38488E");
            Shape("M 457 299 C 503 351 459 414 468 451 C 480 484 524 449 543 414 L 539 297 Z","34437D");
            SeaCut("M 262 308 C 256 334 246 357 255 382 C 264 382 273 387 279 390 L 268 400 L 269 418 L 253 436 L 250 451 L 212 451 L 206 477 L 186 449 L 196 315 Z");
            Shape("M 451 377 C 455 420 480 442 443 475 C 462 476 477 472 480 460 C 477 483 498 493 509 492 C 480 469 516 444 527 411 L 512 366 Z","34437D");
            Shape("M 468 366 C 478 414 508 434 469 466 C 510 455 497 407 487 372 Z","455DA4");
            Shape("M 289 345 C 244 382 242 428 263 449 C 282 468 237 458 248 482 C 249 459 282 492 304 468 C 267 455 291 426 297 395 Z","354686");
            Shape("M 263 379 C 242 404 250 436 273 451 C 246 413 279 406 289 386 C 281 395 263 399 263 379 Z","5066AF");
            Arc("272F65",1.5f,249,478,243,456,281,469,264,448);
            Shape("M 456 386 C 459 410 457 452 430 461 C 461 466 499 415 456 386 Z","3F5099");
            Shape("M 470 392 C 497 438 425 482 507 499 C 475 466 510 429 470 392 Z","354686");
            SeaCut("M 508 304 L 520 310 C 527 319 553 332 580 328 L 608 333 L 654 368 L 651 474 L 599 498 L 586 520 L 514 518 L 480 495 L 489 479 L 505 458 L 511 447 L 498 419 L 497 394 L 466 381 L 466 359 Z");
            End(s);
        }
        void SeaBodice(){
            // Underpainting replaces occluded sleeve, sash and neckline pixels.
            Shape("M 360 325 L 396 328 L 403 375 L 361 387 Z","F9C6B4","492B3A",2);
            Shape("M 319 376 C 351 355 396 357 423 371 C 449 406 428 439 414 475 L 315 473 C 318 429 291 401 319 376 Z","282847","151529",2);
            SeaCut("M 310 417 L 308 399 C 309 378 318 364 332 357 L 364 361 L 369 358 L 401 357 L 412 369 L 424 365 C 407 389 429 402 423 427 L 415 452 L 415 468 L 316 469 L 315 446 Z");
        }
        void SeaSkirt(float angle){
            var state=SeaHinge(373,470,angle);
            Shape("M 316 464 L 412 465 L 486 522 L 270 551 Z","282646","1C162C",2);
            Shape("M 314 469 L 405 473 C 423 493 421 518 411 538 L 274 544 C 283 506 299 486 314 469 Z","FFF8F4","3D3046",1.8f);
            Shape("M 406 479 C 437 460 469 490 502 519 L 488 535 L 421 495 Z","CDC6DD","241B37",2);
            SeaCut("M 314 467 L 417 469 L 405 478 L 412 506 L 453 519 L 468 504 L 505 528 L 548 575 L 548 612 L 519 618 L 505 622 L 482 631 L 460 635 L 451 642 L 432 643 L 416 649 L 397 646 L 389 653 L 373 652 L 364 649 L 351 652 L 337 647 L 317 645 L 287 634 L 188 625 L 193 524 L 285 492 L 302 491 Z");
            End(state);
        }
        void SeaHead(float time,float nod,float fin,float curl,bool sleeping,float chew){
            var s=SeaHinge(380,354,nod);
            var left=SeaHinge(258,275,-fin*.72f);
            SeaCut("M 191 262 L 252 249 L 254 303 L 184 308 Z");
            End(left);
            var right=SeaHinge(526,277,fin);
            SeaCut("M 521 256 L 551 251 L 577 259 L 656 298 L 654 329 L 582 326 C 564 324 536 320 522 301 Z");
            End(right);
            var strand=SeaHinge(432,94,curl);
            SeaCut("M 345 22 L 451 20 L 441 90 L 424 84 L 414 71 L 396 60 L 352 86 Z");
            End(strand);
            SeaCut("M 224 209 L 318 96 L 355 89 L 382 80 L 400 72 L 421 80 L 476 84 L 556 133 L 590 259 L 575 262 L 550 251 L 529 257 L 524 254 C 519 297 515 331 503 340 L 497 345 C 481 395 422 367 449 410 C 424 416 411 380 427 361 L 437 351 C 406 358 345 368 299 333 L 303 353 C 308 379 280 394 262 378 C 282 380 286 362 271 352 C 263 340 266 324 269 296 L 264 317 L 253 312 L 252 272 L 230 238 Z");
            var expression=At(0,0,0,.5f,.5f);
            WhaleFace(false,sleeping,chew);
            if(festiveHat)HatAt(801,255,6,3.1f,time);
            else SeaPin(590,299,2.65f,time);
            End(expression);End(s);
        }
    }
}
